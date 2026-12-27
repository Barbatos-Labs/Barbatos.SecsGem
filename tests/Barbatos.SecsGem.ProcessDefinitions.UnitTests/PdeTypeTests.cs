// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.ProcessDefinitions.UnitTests;

/// <summary>The codes against their tables, and what a condition means.</summary>
public sealed class PdeTypeTests
{
    private static readonly PdeDescription[] Elements =
    [
        Element("U1", (PdeAttribute.Name, "etch poly"), (PdeAttribute.CreateDate, "2025-03-01T00:00:00"), (PdeAttribute.Author, "lan")),
        Element("U2", (PdeAttribute.Name, "etch oxide"), (PdeAttribute.CreateDate, "2026-01-15T00:00:00")),
        Element("U3", (PdeAttribute.Name, "clean"), (PdeAttribute.CreateDate, "2026-07-02T00:00:00"), (PdeAttribute.Author, "minh")),
    ];

    [Fact]
    public void Every_code_is_the_catalogues()
    {
        // Where a name is not the catalogue's own words, those words are here: a code that has some name says
        // nothing of whether it has the right one.
        Check<PdeAttribute>("PDEATTRIBUTE", first: 1, last: 255, (nameof(PdeAttribute.GroupId), "gid"));
        Check<PdeComparison>(
            "COMPARISONOPERATOR",
            (nameof(PdeComparison.Contains), "Contains the text"),
            (nameof(PdeComparison.DoesNotContain), "Does not contain the text"));
        Check<PdeListStatus>("DIRRSPSTAT");
        Check<PdeDeleteStatus>("DELRSPSTAT");
        Check<PdeGetStatus>("GETRSPSTAT", (nameof(PdeGetStatus.Given), "Fetched"));
        Check<PdePermissionStatus>("RTSRSPSTAT", (nameof(PdePermissionStatus.Granted), "Ready"));
        Check<PdeSendStatus>(
            "SENDRSPSTAT",
            (nameof(PdeSendStatus.NoMatchingExecutionTarget), "No match for the execution target"),
            (nameof(PdeSendStatus.CannotOverwrite), "Exists, and cannot be overwritten now"),
            (nameof(PdeSendStatus.NotAllowed), "Transfer not allowed"));
        Check<PdeResolveStatus>(
            "RESPDESTAT",
            (nameof(PdeResolveStatus.ResolutionDenied), "PDE reference resolution denied"),
            (nameof(PdeResolveStatus.ReferenceNotFound), "PDE reference not found"),
            (nameof(PdeResolveStatus.NotFound), "PDE not found"));
        Check<PdeVerifyStatus>(
            "VERIFYRSPSTAT",
            (nameof(PdeVerifyStatus.MapNotFound), "PDE reference not found"),
            (nameof(PdeVerifyStatus.ResolutionDenied), "PDE reference resolution denied"),
            (nameof(PdeVerifyStatus.ReferenceNotFound), "PDE reference not found"),
            (nameof(PdeVerifyStatus.NotFound), "PDE not found"));
        Check<PdeVerification>("VERIFYTYPE");
        Check<PdeVerificationDepth>(
            "VERIFYDEPTH",
            (nameof(PdeVerificationDepth.TargetOnly), "The target alone"),
            (nameof(PdeVerificationDepth.WithReferences), "The target and everything it refers to"));
        Check<PdeGrant>(
            "GRANT",
            first: 0,
            last: 3,
            (nameof(PdeGrant.Granted), "Permission granted"),
            (nameof(PdeGrant.Busy), "Busy, try again"),
            (nameof(PdeGrant.NoSpace), "No space available"));
        Assert.Equal(4, (byte)PdeGrant.Other);

        Assert.True(SecsCatalog.TryGetDataItem("SENDRESULT", out var result));
        Assert.False(result!.IsCoded);
    }

    private static void Check<T>(string item, params (string Name, string Words)[] words)
        where T : struct, Enum
        => Check<T>(item, 0, 255, words);

    private static void Check<T>(string item, int first, int last, params (string Name, string Words)[] words)
        where T : struct, Enum
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var row));

        for (var code = first; code <= last; code++)
        {
            var name = Enum.GetName((T)(object)(byte)code);
            var expected = words.FirstOrDefault(one => one.Name == name).Words ?? name;

            Assert.Equal(
                (code, expected?.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant()),
                (code, row!.MeaningOf(code.ToString(CultureInfo.InvariantCulture))?.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant()));
        }
    }

    [Fact]
    public void A_condition_takes_what_the_list_for_conditions_has()
    {
        Assert.True(SecsCatalog.TryGetDataItem("PDEATTRIBUTENAME", out var row));

        for (var code = 0; code < 256; code++)
        {
            var attribute = (PdeAttribute)code;
            var isThere = row!.MeaningOf(code.ToString(CultureInfo.InvariantCulture)) is { } meaning && meaning != "Reserved";

            if (isThere)
            {
                Assert.Equal(attribute, new PdeCondition(attribute, PdeComparison.EqualTo, "x").Attribute);
            }
            else
            {
                Assert.Throws<ArgumentOutOfRangeException>("attribute", () => new PdeCondition(attribute, PdeComparison.EqualTo, "x"));
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>("comparison", static () => new PdeCondition(PdeAttribute.Name, (PdeComparison)8, "x"));
        Assert.Throws<ArgumentNullException>("value", static () => new PdeCondition(PdeAttribute.Name, PdeComparison.EqualTo, (PdeValue)null!));
        Assert.Throws<ArgumentNullException>("text", static () => new PdeCondition(PdeAttribute.Name, PdeComparison.EqualTo, (string)null!));
        Assert.Throws<ArgumentNullException>("value", static () => new PdeValue(null!));
        Assert.Throws<ArgumentNullException>("elements", static () => new PdeQuery().Answer(null!));
        Assert.Throws<ArgumentNullException>("report", static () => new PdeContainerReportedEventArgs(null!));
        Assert.Throws<ArgumentNullException>("connection", static () => new PdePeer(null!));
    }

    [Theory]
    [InlineData(PdeAttribute.Name, PdeComparison.EqualTo, "clean", "U3")]
    [InlineData(PdeAttribute.Name, PdeComparison.EqualTo, "Clean", "")]
    [InlineData(PdeAttribute.Name, PdeComparison.NotEqualTo, "clean", "U1,U2")]
    [InlineData(PdeAttribute.CreateDate, PdeComparison.LessThan, "2026-01-15T00:00:00", "U1")]
    [InlineData(PdeAttribute.CreateDate, PdeComparison.LessThanOrEqualTo, "2026-01-15T00:00:00", "U1,U2")]
    [InlineData(PdeAttribute.CreateDate, PdeComparison.GreaterThan, "2026-01-15T00:00:00", "U3")]
    [InlineData(PdeAttribute.CreateDate, PdeComparison.GreaterThanOrEqualTo, "2026-01-15T00:00:00", "U2,U3")]
    [InlineData(PdeAttribute.Name, PdeComparison.Contains, "etch", "U1,U2")]
    [InlineData(PdeAttribute.Name, PdeComparison.Contains, "ETCH", "")]
    [InlineData(PdeAttribute.Name, PdeComparison.DoesNotContain, "etch", "U3")]
    [InlineData(PdeAttribute.Author, PdeComparison.NotEqualTo, "lan", "U3")]
    public void A_condition_is_said_of_the_attribute(PdeAttribute attribute, PdeComparison comparison, string value, string expected)
    {
        var listing = new PdeQuery { Conditions = [new PdeCondition(attribute, comparison, value)] }.Answer(Elements);

        Assert.True(listing.IsSuccessful);
        Assert.Equal(expected, string.Join(',', listing.Elements.Select(static one => one.Uid)));
        Assert.All(listing.Elements, static one => Assert.Empty(one.Attributes));
    }

    [Fact]
    public void Every_condition_has_to_be_met_and_what_was_asked_for_is_said()
    {
        var listing = new PdeQuery
        {
            Conditions =
            [
                new PdeCondition(PdeAttribute.Name, PdeComparison.Contains, "etch"),
                new PdeCondition(PdeAttribute.CreateDate, PdeComparison.GreaterThan, "2026"),
            ],
            Attributes = [PdeAttribute.Author, PdeAttribute.CreateDate, PdeAttribute.Name],
        }.Answer(Elements);

        // It has no author, and that is left out.
        var one = Assert.Single(listing.Elements);
        Assert.Equal(("U2", "CreateDate,Name"), (one.Uid, string.Join(',', one.Attributes.Select(static it => it.Attribute))));
        Assert.Equal("etch oxide", one.Find(PdeAttribute.Name)?.Text);
        Assert.Null(one.Find(PdeAttribute.Author));

        Assert.Equal(3, new PdeQuery().Answer(Elements).Elements.Count);
    }

    [Fact]
    public void Two_that_cannot_be_compared_are_a_bad_filter_and_not_an_empty_directory()
    {
        PdeDescription[] elements = [new PdeDescription("U1", [new PdeAttributeValue(PdeAttribute.Executable, PdeValue.From(true)), new PdeAttributeValue(PdeAttribute.Name, "a")])];

        Assert.Single(Ask(new PdeCondition(PdeAttribute.Executable, PdeComparison.EqualTo, PdeValue.From(true))).Elements);
        Assert.Empty(Ask(new PdeCondition(PdeAttribute.Executable, PdeComparison.EqualTo, PdeValue.From(false))).Elements);

        foreach (var comparison in Enum.GetValues<PdeComparison>())
        {
            // The first condition is not met. The second is wrong all the same.
            var answer = Ask(
                new PdeCondition(PdeAttribute.Name, PdeComparison.EqualTo, "b"),
                new PdeCondition(PdeAttribute.Executable, comparison, "yes"));

            Assert.Equal((PdeListStatus.BadFilter, "Executable cannot be compared with that value."), (answer.Status, answer.Text));
            Assert.Empty(answer.Elements);
        }

        PdeListing Ask(params PdeCondition[] conditions) => new PdeQuery { Conditions = conditions }.Answer(elements);
    }

    [Fact]
    public void A_value_outlives_the_item_it_came_from()
    {
        PdeValue value;

        using (var item = SecsItem.L(SecsItem.A("lot"), SecsItem.U4(7)))
        {
            value = new PdeValue(item);
        }

        using var copy = value.CreateItem();
        Assert.Equal((2, 7u), (copy.Count, copy[1].FirstValueOrDefault<uint>()));
        Assert.Null(value.Text);
        Assert.Equal(copy.ToString(), value.ToString());
        Assert.Equal("a", PdeValue.From("a").ToString());
    }

    [Fact]
    public void Success_is_said_of_every_element()
    {
        Assert.True(new PdeOutcome<PdeGetStatus>("U", PdeGetStatus.Given).IsSuccessful);
        Assert.False(new PdeOutcome<PdeVerifyStatus>("U", PdeVerifyStatus.NotVerified).IsSuccessful);

        Assert.False(new PdeContainer { Outcomes = [] }.IsComplete);
        Assert.True(new PdeContainer { Outcomes = [new("U", PdeGetStatus.Given)] }.IsComplete);
        Assert.False(new PdeContainer { Outcomes = [new("U", PdeGetStatus.Given), new("V", PdeGetStatus.Locked)] }.IsComplete);

        Assert.False(new PdeContainerReport { Elements = [] }.IsSuccessful);
        Assert.True(new PdeContainerReport { Elements = [new("U")] }.IsSuccessful);
        Assert.False(new PdeContainerReport { Elements = [new("U"), new("V", PdeSendStatus.CannotOverwrite)] }.IsSuccessful);

        Assert.True(new PdeResolution().IsSuccessful);
        Assert.False(new PdeResolution { Outcomes = [new("U", PdeResolveStatus.Resolved), new("V", PdeResolveStatus.NotFound)] }.IsSuccessful);

        Assert.True(PdePermission.Granted.IsGranted);
        Assert.False(new PdePermission(PdePermissionStatus.ContainerTooLarge).IsGranted);
    }

    private static PdeDescription Element(string uid, params (PdeAttribute Attribute, string Text)[] attributes)
        => new(uid, [.. attributes.Select(static one => new PdeAttributeValue(one.Attribute, one.Text))]);
}
