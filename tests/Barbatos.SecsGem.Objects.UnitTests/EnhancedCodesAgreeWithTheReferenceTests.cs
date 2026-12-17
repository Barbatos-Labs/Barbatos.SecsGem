// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>
/// S2F50's two code tables against the reference's, which makes this package the fourth reader of
/// both items to be asserted.
/// </summary>
/// <remarks>
/// <c>HCACK</c> and <c>CPACK</c> were each said to be asserted in three packages -
/// <c>Barbatos.SecsGem.Gem</c>, <c>Barbatos.SecsGem.Subsystems</c> and
/// <c>Barbatos.SecsGem.ProcessJobs</c> - while this one has read both off S2F50 since the enhanced
/// half of stream 2 went in. Chapter 100 found the fourth reader by closing the same defect at the
/// other two hosts. Asserting against the reference's table rather than against another package's
/// enum is what makes the agreement transitive.
/// </remarks>
public class EnhancedCodesAgreeWithTheReferenceTests
{
    private static SecsDataItemInfo Item(string name)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item), name);
        return item!;
    }

    [Fact]
    public void The_command_acknowledgement_is_HCACKs_table_with_a_member_at_the_first_reserved_code()
    {
        var hcack = Item("HCACK");

        // Seven named codes and a reserved range, so eight rows and eight members - the last the
        // catch-all at the boundary, which this enum did not have until chapter 101.
        Assert.Equal(8, hcack.Codes.Count);
        Assert.Equal("7-63", hcack.Codes[^1].Value);

        Assert.Equal((byte)0, (byte)EnhancedCommandAcknowledgement.Accepted);
        Assert.Equal((byte)1, (byte)EnhancedCommandAcknowledgement.InvalidCommand);
        Assert.Equal((byte)2, (byte)EnhancedCommandAcknowledgement.CannotPerformNow);
        Assert.Equal((byte)3, (byte)EnhancedCommandAcknowledgement.InvalidParameter);
        Assert.Equal((byte)4, (byte)EnhancedCommandAcknowledgement.CompletionLater);
        Assert.Equal((byte)5, (byte)EnhancedCommandAcknowledgement.AlreadyInDesiredCondition);
        Assert.Equal((byte)6, (byte)EnhancedCommandAcknowledgement.NoSuchObject);
        Assert.Equal((byte)7, (byte)EnhancedCommandAcknowledgement.Other);

        Assert.Equal("No such object exists", hcack.Codes[6].Meaning);
        Assert.Equal(hcack.Codes.Count, Enum.GetValues<EnhancedCommandAcknowledgement>().Length);
    }

    [Fact]
    public void The_parameter_acknowledgement_is_CPACKs_table_and_says_its_zero_is_its_own()
    {
        var cpack = Item("CPACK");

        // The table starts at 1 and reserves 4 to 63. This enum adds a zero, as ProcessJobs' does,
        // because a provider may list a parameter it accepted - and the first reserved code is the
        // member every reserved or unreadable code folds onto.
        Assert.DoesNotContain("0", cpack.Codes.Select(code => code.Value));
        Assert.Equal(["1", "2", "3", "4-63"], cpack.Codes.Select(code => code.Value));

        Assert.Equal((byte)0, (byte)EnhancedParameterAcknowledgement.Accepted);
        Assert.Equal((byte)1, (byte)EnhancedParameterAcknowledgement.NameDoesNotExist);
        Assert.Equal((byte)2, (byte)EnhancedParameterAcknowledgement.IllegalValue);
        Assert.Equal((byte)3, (byte)EnhancedParameterAcknowledgement.IllegalFormat);
        Assert.Equal((byte)4, (byte)EnhancedParameterAcknowledgement.Error);

        Assert.Equal(cpack.Codes.Count + 1, Enum.GetValues<EnhancedParameterAcknowledgement>().Length);
    }
}
