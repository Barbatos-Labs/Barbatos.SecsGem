// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>Object specifiers, and the values and the refusals that providers build.</summary>
public class ObjectNameTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("Chamber:PM1>", "Chamber/PM1")]
    [InlineData("Chamber:PM1", "Chamber/PM1")]
    [InlineData("PM1", "/PM1")]
    [InlineData("PM1>", "/PM1")]
    [InlineData("Chamber:PM1>Wafer:W01>", "Chamber/PM1 Wafer/W01")]
    [InlineData("Chamber:PM1>W01", "Chamber/PM1 /W01")]
    [InlineData("Buffer:SHELF:3>", "Buffer/SHELF:3")]
    public void A_specifier_is_a_path_of_types_and_identifiers(string specification, string expected)
    {
        Assert.True(ObjectName.TryParse(specification, out var path));
        Assert.Equal(expected, string.Join(' ', path.Select(static one => $"{one.ObjectType}/{one.ObjectId}")));
    }

    [Theory]
    [InlineData(">")]
    [InlineData("Chamber:>")]
    [InlineData(":")]
    [InlineData("Chamber:PM1>>")]
    [InlineData(">Chamber:PM1>")]
    public void One_with_a_part_that_names_nothing_is_not_a_specifier(string specification)
    {
        Assert.False(ObjectName.TryParse(specification, out var path));
        Assert.Empty(path);
    }

    [Fact]
    public void A_name_is_written_the_way_it_is_read()
    {
        ObjectName chamber = new("Chamber", "PM1");
        ObjectName wafer = new(string.Empty, "W01");

        Assert.Equal("Chamber:PM1>W01>", ObjectName.Format(chamber, wafer));
        Assert.True(ObjectName.TryParse(ObjectName.Format(chamber, wafer), out var path));
        Assert.Equal([chamber, wafer], path);
        Assert.Equal(string.Empty, ObjectName.Format());
        Assert.Throws<ArgumentNullException>(static () => ObjectName.TryParse(null!, out _));
        Assert.Throws<ArgumentNullException>(static () => ObjectName.Format(null!));
    }

    [Fact]
    public void A_refusal_says_why()
    {
        Assert.Throws<ArgumentException>(static () => ObjectCreateResult.Refused());
        Assert.Throws<ArgumentException>(static () => ObjectAttachResult.Refused());
        Assert.Throws<ArgumentException>(static () => ObjectActionResult.Refused());
        Assert.Throws<ArgumentException>(static () => ObjectCreateResult.Created(string.Empty));

        Assert.Empty(ObjectCreateResult.Created("PM1").Errors);
        Assert.Null(ObjectAttachResult.Refused(ObjectErrors.ReadOnly("State")).Token);
    }

    [Fact]
    public void What_cannot_be_set_is_told_apart()
    {
        static ObjectAttribute Of(string name) => new() { Name = name, Value = SecsItem.A("x") };

        var errors = ObjectErrors.NotSettable(
            "Chamber",
            [Of("Recipe"), Of("State"), Of("Colour")],
            known: ["Recipe", "State"],
            settable: ["Recipe"]);

        Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute, ServiceErrorCodes.UnknownAttributeName], errors.Select(static error => error.Code!.Value));
        Assert.Contains("Colour", errors[1].Text, StringComparison.Ordinal);
    }
}
