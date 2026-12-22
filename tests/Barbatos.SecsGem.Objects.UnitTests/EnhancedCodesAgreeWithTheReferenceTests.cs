// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>S2F50's two code tables against the reference's.</summary>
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
    public void The_parameter_acknowledgement_is_CEPACKs_table()
    {
        // Not CPACK's, which has no nought and reserves from 4.
        var cepack = Item("CEPACK");

        Assert.Equal(["0", "1", "2", "3", "4", "5-63"], cepack.Codes.Select(code => code.Value));

        Assert.Equal((byte)0, (byte)EnhancedParameterAcknowledgement.Accepted);
        Assert.Equal((byte)1, (byte)EnhancedParameterAcknowledgement.NameDoesNotExist);
        Assert.Equal((byte)2, (byte)EnhancedParameterAcknowledgement.IllegalValue);
        Assert.Equal((byte)3, (byte)EnhancedParameterAcknowledgement.IllegalFormat);
        Assert.Equal((byte)4, (byte)EnhancedParameterAcknowledgement.NotValidAsUsed);
        Assert.Equal((byte)5, (byte)EnhancedParameterAcknowledgement.Error);

        Assert.Equal(cepack.Codes.Count, Enum.GetValues<EnhancedParameterAcknowledgement>().Length);
    }
}
