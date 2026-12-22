// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// Every acknowledgement enum here against the code table its item defines.
/// </summary>
/// <remarks>
/// <para>
/// <strong>This file exists because twelve of them were wrong the same way.</strong> E5 gives most
/// acknowledgement items a reserved range - 7 to 63 for <c>ACKC7</c>, 3 to 63 for <c>ONLACK</c>,
/// and so on - and <c>GemHost</c> used to cast the arriving code straight to its enum. An
/// equipment answering S1F18 with 40 produced an <c>ONLACK</c> value with no name, and a caller
/// switching on it fell through every case.
/// </para>
/// <para>
/// <c>HCACK</c> was fixed on its own two chapters earlier, and the other twelve were not, because
/// nothing compared the enums with the tables. This test is that comparison, so the fourteenth
/// cannot be missed the way the twelve were - and it is driven as well as compared, in
/// <c>GemReservedAcknowledgementTests</c>, because a boundary that is right in an enum and unused
/// in the reader would pass this file and fail a machine.
/// </para>
/// <para>
/// <strong>And the fourteenth was missed.</strong> The coverage chapter that implemented S2F21
/// wrote <c>GemRemoteCommandAcknowledgement</c> with <c>CMDA</c>'s three named codes and no member
/// at 3, which is the hole this file was built to stop - the author of the file and the author of
/// the enum being the same, two chapters apart. It was caught by the shared-item rule rather than
/// by this test, because another package read the item as well at the time. It has a member at 3
/// now, and <c>CMDA</c> is in the table below so a third chapter cannot repeat it. What the episode says about the method is that an enum written in the
/// same chapter as its reader gets no second pair of eyes, and the table is the only second pair
/// there is.
/// </para>
/// </remarks>
public class GemAcknowledgementsAgreeWithTheReferenceTests
{
    /// <summary>Each enum, the item it reads, and where that item's reserved range starts.</summary>
    /// <remarks>
    /// The boundary is the enum's catch-all member, so this table is the whole claim in one place:
    /// a reader that disagreed with it would be folding the wrong codes.
    /// </remarks>
    public static TheoryData<string, byte, int> Guarded => new()
    {
        { "OFLACK", 1, 2 },
        { "ONLACK", 3, 4 },
        { "EAC", 4, 5 },
        { "TIACK", 2, 3 },
        { "DRACK", 5, 6 },
        { "LRACK", 6, 7 },
        { "ERACK", 2, 3 },
        { "ACKC5", 1, 2 },
        { "ACKC6", 1, 2 },
        { "ACKC10", 3, 4 },
        { "PPGNT", 6, 7 },
        { "ACKC7", 7, 8 },
        { "ACKC7A", 6, 7 },
        { "HCACK", 7, 8 },
        { "CMDA", 3, 4 },
        { "GRANT6", 3, 4 },
        { "GRANT", 4, 5 },

        { "COMMACK", 2, 3 },
        { "TIAACK", 6, 7 },
        { "RAC", 2, 3 },
        { "SPAACK", 1, 2 },
        { "CSAACK", 4, 5 },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Guarded))]
    public void The_reserved_range_starts_where_this_package_says_it_does(string item, byte reserved, int members)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));

        // The named codes run 0 to reserved-1, and then one row covers the rest. So the table has
        // exactly `reserved` named codes plus that row, which is the arithmetic the enum mirrors.
        Assert.Equal(members, defined!.Codes.Count);
        Assert.Equal(reserved, (byte)(defined.Codes.Count - 1));

        var last = defined.Codes[^1];

        Assert.Contains('-', last.Value);
        Assert.StartsWith($"{reserved}-", last.Value, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public void Every_guarded_enum_has_its_catch_all_member_at_the_boundary()
    {
        // The other half of the claim: the table says where the reserved range starts, and the
        // enum must have a member there. Named Other everywhere except the three whose single
        // non-zero member already covers the whole range - ACKC5, ACKC6 and the spool reply name
        // only a zero, so Error and Denied are the range.
        Assert.Equal((byte)1, (byte)GemOfflineAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemOnlineAcknowledgement.Other);
        Assert.Equal((byte)4, (byte)GemEquipmentConstantAcknowledgement.Other);
        Assert.Equal((byte)2, (byte)GemTimeAcknowledgement.Other);
        Assert.Equal((byte)5, (byte)GemDefineReportAcknowledgement.Other);
        Assert.Equal((byte)6, (byte)GemLinkReportAcknowledgement.Other);
        Assert.Equal((byte)2, (byte)GemEnableEventAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemTerminalAcknowledgement.Other);
        Assert.Equal((byte)6, (byte)GemProcessProgramGrant.Other);
        Assert.Equal((byte)7, (byte)GemProcessProgramAcknowledgement.Other);
        Assert.Equal((byte)6, (byte)GemProcessProgramErrorCode.Other);
        Assert.Equal((byte)7, (byte)GemHostCommandAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemRemoteCommandAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemMultiBlockGrant.Other);
        Assert.Equal((byte)4, (byte)GemGrant.Other);
        Assert.Equal((byte)3, (byte)GemSpooledDataAcknowledgement.Other);
        Assert.Equal((byte)2, (byte)GemSpoolSelectionAcknowledgement.Other);

        Assert.Equal((byte)1, (byte)GemAlarmAcknowledgement.Error);
        Assert.Equal((byte)1, (byte)GemReportAcknowledgement.Error);
    }

    [Fact(Timeout = 15_000)]
    public void The_parameter_acknowledgement_starts_at_one_because_the_item_does()
    {
        // CPACK is the one acknowledgement in the reference with no code zero - S2F42's list
        // carries the parameters that were wrong - so it cannot sit in the Guarded table, whose
        // arithmetic assumes the names run from zero. This package reads it since GemHost started
        // handing S2F42's list back, and Barbatos.SecsGem.Subsystems reads it for S18F2 the same way,
        // member for member and name for name. Each asserts the reference's own table, which is
        // what keeps the two in step.
        Assert.True(SecsCatalog.TryGetDataItem("CPACK", out var cpack));
        Assert.Equal(4, cpack!.Codes.Count);
        Assert.Equal("1", cpack.Codes[0].Value);
        Assert.Equal("4-63", cpack.Codes[^1].Value);
        Assert.DoesNotContain(cpack.Codes, code => code.Value == "0");

        Assert.Equal<byte[]>(
            [1, 2, 3, 4],
            [.. Enum.GetValues<GemCommandParameterAcknowledgement>().Select(value => (byte)value)]);

        // SubsystemParameterAcknowledgement's names exactly: two enums for one item that disagree on
        // a name are a trap for anybody reading both.
        Assert.Equal<string[]>(
            ["UnknownName", "IllegalValue", "IllegalFormat", "Other"],
            Enum.GetNames<GemCommandParameterAcknowledgement>());
    }

    [Fact(Timeout = 15_000)]
    public void No_guarded_enum_has_a_member_beyond_its_boundary()
    {
        // Because a member above the catch-all could never be reached: the reader folds everything
        // from the boundary upwards onto one value. A member at 8 in an enum whose item reserves
        // 7 to 63 would be dead code pretending to be a code.
        AssertHighest<GemOfflineAcknowledgement>(1);
        AssertHighest<GemOnlineAcknowledgement>(3);
        AssertHighest<GemEquipmentConstantAcknowledgement>(4);
        AssertHighest<GemTimeAcknowledgement>(2);
        AssertHighest<GemDefineReportAcknowledgement>(5);
        AssertHighest<GemLinkReportAcknowledgement>(6);
        AssertHighest<GemEnableEventAcknowledgement>(2);
        AssertHighest<GemAlarmAcknowledgement>(1);
        AssertHighest<GemSpooledDataAcknowledgement>(3);
        AssertHighest<GemSpoolSelectionAcknowledgement>(2);
        AssertHighest<GemTerminalAcknowledgement>(3);
        AssertHighest<GemProcessProgramGrant>(6);
        AssertHighest<GemProcessProgramAcknowledgement>(7);
        AssertHighest<GemProcessProgramErrorCode>(6);
        AssertHighest<GemHostCommandAcknowledgement>(7);
        AssertHighest<GemCommandParameterAcknowledgement>(4);
        AssertHighest<GemRemoteCommandAcknowledgement>(3);
        AssertHighest<GemMultiBlockGrant>(3);
        AssertHighest<GemReportAcknowledgement>(1);
    }

    [Fact(Timeout = 15_000)]
    public void The_trace_acknowledgement_is_TIAACKs_table()
    {
        _ = TestContext.Current.CancellationToken;

        // Six codes, which this package always had and its old reference did not: the entry there
        // was inferred from the item's name. Two sources print these.
        Assert.True(SecsCatalog.TryGetDataItem("TIAACK", out var tiaack));
        Assert.True(tiaack!.AreCodesConfirmed);

        Assert.Equal<string[]>(
            [
                "Everything correct", "Too many SVIDs", "No more traces allowed", "Invalid period",
                "Unknown SVID", "Invalid REPGSZ", "Reserved",
            ],
            [.. tiaack.Codes.Select(code => code.Meaning)]);

        Assert.Equal(7, Enum.GetValues<GemTraceAcknowledgement>().Length);
        Assert.Equal((byte)1, (byte)GemTraceAcknowledgement.TooManyVariables);
        Assert.Equal((byte)6, (byte)GemTraceAcknowledgement.Other);
        Assert.Equal<string[]>(["Accepted", "Denied", "Other"], Enum.GetNames<GemCommunicationAcknowledgement>());
        Assert.Equal((byte)2, (byte)GemCommunicationAcknowledgement.Other);
    }

    [Fact(Timeout = 15_000)]
    public void The_items_served_from_a_second_package_agree_with_the_table_and_so_name_for_name()
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Equal<string[]>(["Ok", "Busy", "NoSpace", "Other"], Enum.GetNames<GemMultiBlockGrant>());
        Assert.Equal<string[]>(["Permission granted", "Busy, try again", "Not interested", "Reserved"], Meanings("GRANT6"));

        Assert.Equal<string[]>(
            ["Performed", "DoesNotExist", "CannotPerformNow", "Other"],
            Enum.GetNames<GemRemoteCommandAcknowledgement>());
        Assert.Equal<string[]>(
            ["Completed or done", "Command does not exist", "Cannot perform now", "Reserved"],
            Meanings("CMDA"));

        Assert.Equal<string[]>(
            ["Accepted", "Busy", "NoSpace", "DuplicateOrInvalid", "Other"],
            Enum.GetNames<GemGrant>());
        Assert.Equal<string[]>(
            ["Permission granted", "Busy, try again", "No space available", "Duplicate DATAID", "Reserved"],
            Meanings("GRANT"));

        Assert.Equal<string[]>(
            ["Accepted", "UnknownConstant", "Busy", "OutOfRange", "Other"],
            Enum.GetNames<GemEquipmentConstantAcknowledgement>());
        Assert.Equal<string[]>(
            [
                "Accepted", "Denied, at least one constant does not exist", "Denied, busy",
                "Denied, at least one constant out of range", "Reserved",
            ],
            Meanings("EAC"));

        Assert.Equal<string[]>(["Ok", "Denied", "Other"], Enum.GetNames<GemResetAcknowledgement>());
        Assert.Equal<string[]>(["Reset to be done", "Reset denied", "Reserved"], Meanings("RAC"));

        Assert.Equal<string[]>(["Accepted", "Error"], Enum.GetNames<GemServiceProgramAcknowledgement>());
        Assert.Equal<string[]>(["Everything correct", "Error"], Meanings("SPAACK"));

        Assert.Equal<string[]>(
            ["Accepted", "Busy", "NoSuchProgram", "InvalidData", "Other"],
            Enum.GetNames<GemServiceProgramRunAcknowledgement>());
        Assert.Equal<string[]>(
            ["Everything correct", "Busy", "SPID does not exist", "Invalid data", "Reserved"],
            Meanings("CSAACK"));
    }

    [Fact(Timeout = 15_000)]
    public void Every_reason_of_limits_and_spooling_has_a_member_with_its_meaning()
    {
        _ = TestContext.Current.CancellationToken;

        Compare<GemVariableLimitAcknowledgement>(
            "LIMITACK",
            "Accepted", "LIMITID does not exist", "UPPERDB above LIMITMAX", "LOWERDB below LIMITMIN",
            "UPPERDB below LOWERDB", "Illegal format for a boundary",
            "ASCII value cannot be translated to a number", "Duplicate limit definition", "Reserved");

        Compare<GemLimitVariableAcknowledgement>(
            "LVACK",
            "Accepted", "Variable does not exist", "Variable has no limits capability",
            "Variable repeated in the message", "Limit value error, see LIMITACK", "Reserved");

        Compare<GemLimitDefinitionAcknowledgement>(
            "VLAACK",
            "Will be performed", "Limit attribute definition error", "Cannot perform now", "Reserved");

        Compare<GemSpoolSelectionAcknowledgement>("RSPACK", "Accepted", "Rejected", "Reserved");

        // The one that starts at 1.
        Compare<GemSpoolStreamAcknowledgement>(
            "STRACK",
            "Spooling not allowed for the stream", "Stream unknown", "Unknown function for the stream",
            "Secondary function specified", "Reserved");

        Compare<GemSpooledDataAcknowledgement>(
            "RSDA",
            "Accepted", "Denied, busy try later", "Denied, spooled data does not exist", "Reserved");

        // The meanings are spelled out so that a table that changes is noticed, and the numbers are
        // compared so that a member that moves is.
        static void Compare<T>(string item, params string[] meanings)
            where T : struct, Enum
        {
            Assert.Equal(meanings, Meanings(item));
            Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
            Assert.True(defined!.AreCodesConfirmed, item);
            Assert.Equal(
                [.. defined.Codes.Select(code => byte.Parse(code.Value.Split('-')[0], CultureInfo.InvariantCulture))],
                Enum.GetValues<T>().Select(value => Convert.ToByte(value, CultureInfo.InvariantCulture)));
            Assert.Equal("Other", Enum.GetNames<T>()[^1]);
        }
    }

    [Fact]
    public void The_two_port_statuses_are_the_items_codes_and_nobody_confirms_them()
    {
        Assert.Equal(["Idle", "Preparing", "Track on", "Stuck in receiver"], Compare<GemInputPortStatus>("TSIP"));
        Assert.Equal(["Idle", "Preparing", "Track on", "Stuck in sender", "Complete"], Compare<GemOutputPortStatus>("TSOP"));

        static string[] Compare<T>(string item)
            where T : struct, Enum
        {
            var meanings = Meanings(item);

            Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
            Assert.False(defined!.AreCodesConfirmed, item);
            Assert.Equal(
                defined.Codes.Select(code => byte.Parse(code.Value, CultureInfo.InvariantCulture)),
                Enum.GetValues<T>().Select(value => Convert.ToByte(value, CultureInfo.InvariantCulture)));
            Assert.Equal(
                meanings.Select(meaning => meaning.Replace(" ", string.Empty, StringComparison.Ordinal)),
                Enum.GetNames<T>(),
                StringComparer.OrdinalIgnoreCase);

            return meanings;
        }
    }

    private static string[] Meanings(string item)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined), item);
        return [.. defined!.Codes.Select(code => code.Meaning)];
    }

    private static void AssertHighest<T>(byte boundary)
        where T : struct, Enum
        => Assert.Equal(
            boundary,
            Enum.GetValues<T>().Max(value => Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture)));
}
