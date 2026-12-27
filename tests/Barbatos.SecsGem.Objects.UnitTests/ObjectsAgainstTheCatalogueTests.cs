// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>Everything both ends send, held against the catalogue: the body, the formats and the codes.</summary>
public class ObjectsAgainstTheCatalogueTests
{
    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_on_streams_1_and_14_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        await using var pair = ObjectPair.Start(workshop);
        await pair.OpenAsync();

        var host = pair.Asker;

        foreach (var (specification, type) in new[] { (string.Empty, "Chamber"), ("Chamber:PM1>", "Wafer"), ("Chamber:PM9>", "Wafer") })
        {
            await host.GetObjectTypesAsync(specification, token);
            await host.GetAttributeNamesAsync([type, "Gripper"], specification, token);
            await host.GetServiceNamesAsync([type, "Gripper"], specification, token);
            await host.GetServiceParameterNamesAsync(type, ["PURGE"], specification, token);
        }

        await host.GetAttributesAsync(
            new ObjectAttributeRequest
            {
                ObjectSpecification = "Chamber:PM1>",
                ObjectType = "Wafer",
                ObjectIds = ["W01", "W02"],
                Qualifiers = [ObjectQualifierOf("Lot", ObjectAttributeRelation.ValueEquals, SecsItem.A("LOT-7"))],
                Attributes = ["Lot", "Colour"],
            },
            static _ => { },
            token);
        await host.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                ObjectSpecification = "Chamber:PM1>",
                ObjectType = "Wafer",
                ObjectIds = ["W01", "W02"],
                Attributes = [Text("Lot", "LOT-8")],
            },
            cancellationToken: token);
        await host.GetAttributeDataAsync("Chamber", ["PM1", "PM9"], ["Capacity", "Colour"], static _ => { }, token);

        await host.CreateAsync("Wafer", [Text("ObjID", "W02"), Text("Lot", "LOT-9")], objectSpecification: "Chamber:PM1>", cancellationToken: token);
        await host.CreateAsync("Gripper", [Text("ObjID", "G1")], cancellationToken: token);
        await host.DeleteAsync("Chamber:PM2>", [Text("Recipe", "ETCH")], cancellationToken: token);
        await host.DeleteAsync("Chamber:PM3>", cancellationToken: token);
        await host.AttachAsync("Chamber:PM1>", [Text("Who", "host")], cancellationToken: token);
        await host.AttachAsync("Chamber:PM3>", cancellationToken: token);
        await host.ActOnAttachedAsync("Chamber:PM1>", ObjectCommand.SetAttributes, Workshop.Token, [Text("Recipe", "CLEAN")], cancellationToken: token);
        await host.ActOnAttachedAsync("Chamber:PM1>", ObjectCommand.Detach, 1, cancellationToken: token);
        await host.ActOnSupervisedAsync("Chamber:PM1>", ObjectCommand.Attach, "Chamber:PM3>", [Text("Recipe", "CLEAN")], cancellationToken: token);
        await host.ActOnSupervisedAsync("Chamber:PM9>", ObjectCommand.Attach, "Chamber:PM3>", cancellationToken: token);

        await host.RequestServiceAsync(
            new ObjectServiceRequest
            {
                ObjectSpecification = "Chamber:PM1>",
                Service = "PURGE",
                OperationId = 17,
                DataId = 5,
                Parameters = [ObjectParameter.Of("GAS", "N2"), ObjectParameter.Of("SECONDS", 30u)],
            },
            cancellationToken: token);
        await host.RequestServiceAsync(new ObjectServiceRequest { ObjectSpecification = "Chamber:PM9>", Service = "PURGE" }, cancellationToken: token);
        await pair.Answerer.CompleteServiceAsync(
            new ObjectServiceCompletion
            {
                OperationId = 17,
                LinkId = Workshop.Link,
                DataId = 5,
                Acknowledgement = ObjectServiceAcknowledgement.NotCompleted,
                Parameters = [ObjectParameter.Of("SECONDS", 12u)],
                Errors = [new ServiceError(ServiceErrorCodes.FailedDueToErrors, "the gas ran out")],
            },
            token);
        await host.InquireAsync(5, 4_000, token);

        // What nobody could read is answered in the same layout. The requests are of no layout at all.
        var before = pair.Witness.Seen.Count;

        foreach (var (stream, function) in ObjectServices.HandledMessages)
        {
            using var reply = await pair.AskAsync(stream, function, SecsItem.L(SecsItem.A("?")), token);
        }

        Assert.All(pair.Witness.Seen.Where((one, at) => at < before || one.Function % 2 == 0), static one => Assert.Null(one.Mismatch));
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal(
            Enumerable.Range(1, 28).Select(static function => (14, function)).Prepend((1, 20)).Prepend((1, 19)),
            pair.Witness.Seen.Select(static one => ((int)one.Stream, (int)one.Function)).Distinct().Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_of_S2F49_fits_its_row()
    {
        await using var pair = EnhancedPair.Start(store => store.SetCommand("PM1", "SET", static _ => new EnhancedCommandResult
        {
            Acknowledgement = EnhancedCommandAcknowledgement.InvalidParameter,
            Parameters =
            [
                new EnhancedParameterResult { Name = "TEMP", Acknowledgement = EnhancedParameterAcknowledgement.IllegalValue },
                new EnhancedParameterResult
                {
                    Name = "ZONES",
                    Acknowledgement = EnhancedParameterAcknowledgement.IllegalValue,
                    Parts =
                    [
                        new EnhancedParameterResult { Name = null, Acknowledgement = EnhancedParameterAcknowledgement.Accepted },
                        new EnhancedParameterResult { Name = null, Acknowledgement = EnhancedParameterAcknowledgement.IllegalValue },
                    ],
                },
            ],
        }));
        await pair.OpenAsync();

        await pair.Host.CommandAsync(
            "PM1",
            "SET",
            [
                ObjectParameter.Of("TEMP", 450u),
                new ObjectParameter { Name = "ZONES", Value = SecsItem.L(SecsItem.U4(1), SecsItem.U4(2)) },
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal([49, 50], pair.Witness.Seen.Select(static one => (int)one.Function).Order());
    }

    [Fact]
    public void Every_message_of_stream_14_is_answered()
    {
        Assert.True(SecsCatalog.TryGetStream(14, out var stream));

        var primaries = stream!.Messages.Where(static row => row.IsPrimary).ToList();

        Assert.Equal(
            primaries.Select(static row => (row.Stream, row.Function)).Order(),
            ObjectServices.HandledMessages.Concat(ObjectServices.HandledCompletions).Where(static one => one.Stream == 14).Order());
        Assert.All(stream.Messages.Where(static row => row.Function > 0), static row => Assert.True(row.IsConfirmed, row.ToString()));
    }

    [Theory]
    [InlineData("OBJACK", typeof(ObjectAcknowledgement), 0)]
    [InlineData("ATTRRELN", typeof(ObjectAttributeRelation), -1)]
    [InlineData("OBJCMD", typeof(ObjectCommand), 0)]
    [InlineData("SVCACK", typeof(ObjectServiceAcknowledgement), 1)]
    [InlineData("DATAACK", typeof(ObjectDataAcknowledgement), 0)]
    [InlineData("HCACK", typeof(EnhancedCommandAcknowledgement), 0)]
    [InlineData("CEPACK", typeof(EnhancedParameterAcknowledgement), 0)]
    public void Every_code_is_one_its_item_prints_and_none_is_missing(string name, Type codes, int beyond)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        // A range is its first code, which every later one is read as.
        var printed = item!.Codes.Select(static code => code.Value.Split('-')[0]);

        // SVCACK prints no range, and its last member is for a code that is none of its own.
        // ATTRRELN prints one and has no member for it: a relation nobody defined is a request refused.
        var mine = Enum.GetValues(codes).Cast<object>()
            .Select(static code => Convert.ToInt32(code, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))
            .SkipLast(beyond);

        Assert.Equal(printed.SkipLast(-beyond), mine);
    }

    [Theory]
    [InlineData("OBJACK", (int)ObjectAcknowledgement.Successful, "Success")]
    [InlineData("OBJACK", (int)ObjectAcknowledgement.Error, "Error")]
    [InlineData("OBJCMD", (int)ObjectCommand.Attach, "Attach")]
    [InlineData("OBJCMD", (int)ObjectCommand.Detach, "Detach")]
    [InlineData("OBJCMD", (int)ObjectCommand.Reattach, "again")]
    [InlineData("OBJCMD", (int)ObjectCommand.SetAttributes, "Set")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.UnknownService, "Service")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.CannotPerformNow, "now")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.InvalidParameter, "parameter")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.CompletionLater, "later")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.NotCompleted, "not completed")]
    [InlineData("SVCACK", (int)ObjectServiceAcknowledgement.NoSuchObject, "object")]
    [InlineData("DATAACK", (int)ObjectDataAcknowledgement.UnknownDataId, "DATAID")]
    [InlineData("DATAACK", (int)ObjectDataAcknowledgement.InvalidParameter, "parameter")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueEquals, "equal")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueIsLess, "less")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueIsLessOrEqual, "less")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueIsGreater, "greater")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueIsInSet, "present")]
    [InlineData("ATTRRELN", (int)ObjectAttributeRelation.ValueIsNotInSet, "not present")]
    [InlineData("CEPACK", (int)EnhancedParameterAcknowledgement.NameDoesNotExist, "Name")]
    [InlineData("CEPACK", (int)EnhancedParameterAcknowledgement.IllegalValue, "Value")]
    [InlineData("CEPACK", (int)EnhancedParameterAcknowledgement.IllegalFormat, "Format")]
    public void A_code_means_what_the_item_says(string name, int code, string word)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        var text = code.ToString(CultureInfo.InvariantCulture);

        Assert.Contains(word, Assert.Single(item!.Codes, one => one.Value.Split('-')[0] == text).Meaning, StringComparison.OrdinalIgnoreCase);
    }

    private static ObjectAttribute Text(string name, string value) => new() { Name = name, Value = SecsItem.A(value) };

    private static ObjectQualifier ObjectQualifierOf(string name, ObjectAttributeRelation relation, SecsItem value)
        => new() { Name = name, Relation = relation, Value = value };
}
