// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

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
/// by this test, because the item had to be compared with
/// <c>Barbatos.SecsGem.ProcessJobs</c>' reading of it, and that package turned out to have the
/// same hole. Both have a member at 3 now, and <c>CMDA</c> is in the table below so a third
/// chapter cannot repeat it. What the episode says about the method is that an enum written in the
/// same chapter as its reader gets no second pair of eyes, and the table is the only second pair
/// there is.
/// </para>
/// <para>
/// The three exceptions are the interesting part. <c>COMMACK</c> names both its codes and reserves
/// nothing, so there is no range to fold and no member to add. And two that this file used to check
/// against the wrong item entirely - S2F24's and S6F24's, found two chapters apart by the same
/// question: which streams name the item this package says it is reading.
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
        { "HCACK", 7, 8 },
        { "CMDA", 3, 4 },
        { "GRANT6", 3, 4 },
        { "GRANT", 4, 5 },

        // Restored by the stream 2 chapter, and the story is worth the two lines. The spool
        // chapter *removed* an RSPACK row from this table, because the table it was asserting
        // belonged to S2F44 - a row nothing here served - while the row being read, S6F24, carries
        // an undefined SPACK. Stream 2 serves S2F44 now, so RSPACK is read at the row that
        // defines it and belongs here again. STRACK comes with it: same row, same table.
        { "RSPACK", 1, 2 },
        { "STRACK", 1, 2 },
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
    public void The_acknowledgements_without_a_reserved_range_are_the_ones_this_package_reads_differently()
    {
        // COMMACK names 0 and 1 and reserves nothing, so GemCommunicationAcknowledgement has two
        // members and GemHost reads it with the plain cast - correctly, and this test is why that
        // is not an oversight.
        Assert.True(SecsCatalog.TryGetDataItem("COMMACK", out var commack));
        Assert.Equal(2, commack!.Codes.Count);
        Assert.DoesNotContain(commack.Codes, code => code.Value.Contains('-', StringComparison.Ordinal));
        Assert.Equal(2, Enum.GetValues<GemCommunicationAcknowledgement>().Length);

        // And the trace acknowledgement, which is where this test was wrong for four chapters.
        //
        // It used to assert against TRACK, on the ground that TRACK "has no table of values at
        // all, so this package's six trace codes come from E30's prose". Every word of that is
        // true of TRACK and none of it is relevant: the item S2F24 carries is TIAACK, and TRACK is
        // a different item altogether - an A[n] named by streams 4 and 17, where it is a
        // *transfer* acknowledgement. The stream 4 sweep found it by asking which streams name
        // TRACK and getting an answer that did not include stream 2.
        Assert.True(SecsCatalog.TryGetDataItem("TRACK", out var track));
        Assert.Equal<byte[]>([4, 17], [.. track!.Streams]);
        Assert.Empty(track.Codes);

        // TIAACK does have a table, and it names two codes: accepted and denied, with no reserved
        // range. So GemTraceAcknowledgement's six members are not a gap in the dictionary being
        // filled from E30's prose - they are a disagreement with the dictionary, and that is a
        // materially different claim from the one this file used to make.
        Assert.True(SecsCatalog.TryGetDataItem("TIAACK", out var tiaack));
        Assert.Equal<byte[]>([2], [.. tiaack!.Streams]);
        Assert.Equal(2, tiaack.Codes.Count);
        Assert.Equal("Accepted", tiaack.MeaningOf("0"));
        Assert.Equal("Denied", tiaack.MeaningOf("1"));
        Assert.DoesNotContain(tiaack.Codes, code => code.Value.Contains('-', StringComparison.Ordinal));

        // And an audit of all 524 rows put a floor under which of the two readings is better,
        // because the reference says - in a note on this very entry - that it inferred TIAACK's
        // meaning from the item's name, and the name it guessed is "Track-In Acknowledge". Not a
        // trace at all. Its own data contradicts the gloss: Streams reads [2] just above, and a
        // track-in acknowledgement would be stream 16's business. So the two-code table is not a
        // competing reading of E5; it is a placeholder written where the source could not place
        // the item, which makes E30's six codes the better reading rather than merely the house
        // one. None of that is carried as data, and the Catalog README says why: a per-item
        // confidence flag would make the entries the source happens not to hedge look verified.

        // Which has a consequence worth stating, because it is the interoperability half: a
        // machine built to the dictionary answers 1 for *every* denial, and this package would
        // report that as TooManyVariables. The six names are only trustworthy from a machine built
        // to E30's prose. What is safe either way is that non-zero means denied.
        Assert.Equal(6, Enum.GetValues<GemTraceAcknowledgement>().Length);
        Assert.Equal((byte)1, (byte)GemTraceAcknowledgement.TooManyVariables);
        Assert.Equal((byte)0, (byte)GemTraceAcknowledgement.Accepted);

        // And the spool acknowledgement, which is the same mistake found again by the same
        // question - and worse, because it was wrong in three places at once.
        //
        // This file used to carry a { "RSPACK", 1, 2 } row, GemHost logged the arriving code as
        // RSPACK, and the enum's own summary called it RSDA. One byte, three names. RSPACK does
        // have a table and that row passed, which is exactly why nothing caught it: the table is
        // real, it just belongs to S2F44 - reset spooling streams, a row nothing here serves.
        Assert.True(SecsCatalog.TryGetDataItem("RSPACK", out var rspack));
        Assert.Equal<byte[]>([2], [.. rspack!.Streams]);

        // What S6F24 actually carries is SPACK, which the reference does not define at all - no
        // format and no table - so there is nothing for this enum to be compared against. That is
        // what makes it an exception rather than a row in the table above.
        Assert.False(SecsCatalog.TryGetDataItem("SPACK", out _));

        // So the two codes are grounded on ACKC6 instead: stream 6's own acknowledgement, carried
        // by four of its rows, zero accepted and 1 to 63 an unexplained refusal. Its table is
        // identical to the one that was being quoted, which is the whole reason this correction
        // moves a name and not a byte - and is why it had to be found by reading rather than by
        // running anything.
        Assert.True(SecsCatalog.TryGetDataItem("ACKC6", out var ackc6));
        Assert.Equal(rspack.Codes.Count, ackc6!.Codes.Count);
        Assert.Equal(rspack.Codes[^1].Value, ackc6.Codes[^1].Value);
        Assert.Equal("Accepted", ackc6.MeaningOf("0"));

        Assert.Equal(2, Enum.GetValues<GemSpooledDataAcknowledgement>().Length);
        Assert.Equal((byte)0, (byte)GemSpooledDataAcknowledgement.Accepted);
        Assert.Equal((byte)1, (byte)GemSpooledDataAcknowledgement.Denied);

        // GemSpooledDataAcknowledgement and GemReportAcknowledgement therefore read one table from
        // two enums, which this repository allows only where each side says so. They do: the spool
        // reply is a different row with a different item name, and folding them into one type
        // would leave a caller of RequestSpooledDataAsync switching on a member called Error.
        Assert.Equal(
            Enum.GetValues<GemReportAcknowledgement>().Length,
            Enum.GetValues<GemSpooledDataAcknowledgement>().Length);

        // And the two stream 2 gaps the same chapter served, which are exceptions for the same
        // reason SPACK is: the reference defines neither, so there is no table to compare against
        // and no reserved range to report.
        //
        // ACKC2 answers S2F4 and S2F8. The inference is ControlPrograms' for ACKC8 - nought is
        // acceptance, read off the eight ACKCn items the reference does define - and it is only
        // worth making because those eight agree about the zero. What they disagree about is
        // everything else, which is why this enum has two members and not seven.
        Assert.False(SecsCatalog.TryGetDataItem("ACKC2", out _));
        Assert.Equal<string[]>(["Accepted", "Error"], Enum.GetNames<GemServiceProgramAcknowledgement>());

        foreach (var sibling in (string[])["ACKC3", "ACKC5", "ACKC6", "ACKC7", "ACKC7A", "ACKC10", "ACKC13", "ACKC15"])
        {
            Assert.True(SecsCatalog.TryGetDataItem(sibling, out var defined), sibling);
            Assert.StartsWith("Accepted", defined!.MeaningOf("0"), StringComparison.Ordinal);
        }

        // PRACK answers S2F28, read off CMDA and HCACK - the two commands this package already
        // serves, both a B whose zero means the command was taken.
        Assert.False(SecsCatalog.TryGetDataItem("PRACK", out _));
        Assert.Equal<string[]>(["Accepted", "Error"], Enum.GetNames<GemInitiateProcessingAcknowledgement>());

        // So three of this package's acknowledgement enums now read an item the reference never
        // defined - SPACK, ACKC2 and PRACK - and all three say accepted or not and no more.
        // Written down because the temptation is to fold them into one type, and the reason not
        // to is that each names a different undefined item: a caller switching on one would be
        // told it was reading another. The fourth two-member enum here, GemSpoolResetAcknowledgement,
        // is not one of them: its items are defined and tabled.
        foreach (var undefined in (string[])["SPACK", "ACKC2", "PRACK"])
        {
            Assert.False(SecsCatalog.TryGetDataItem(undefined, out _), undefined);
        }

        Assert.Equal(2, Enum.GetValues<GemSpooledDataAcknowledgement>().Length);
        Assert.Equal(2, Enum.GetValues<GemServiceProgramAcknowledgement>().Length);
        Assert.Equal(2, Enum.GetValues<GemInitiateProcessingAcknowledgement>().Length);
    }

    [Fact(Timeout = 15_000)]
    public void The_reset_acknowledgement_is_RACs_table_member_for_member_and_name_for_name()
    {
        // S2F20's row calls its item RIACK, which the reference never defines - so this is the
        // fourth enum here grounded somewhere other than its row's own name, and the first grounded
        // on a DEFINITION rather than a family. RAC is the dictionary's reset acknowledgement code:
        // tabled, named from no row, and in the *AC family beside S2F16's EAC.
        Assert.False(SecsCatalog.TryGetDataItem("RIACK", out _));
        Assert.True(SecsCatalog.TryGetDataItem("RAC", out var rac));
        Assert.True(rac!.IsNamedByNoMessage);
        Assert.Equal("U1", rac.FormatToken);

        // Two codes and no reserved range, which is COMMACK's position - so two members, the plain
        // cast in GemHost, and no catch-all to put at a boundary that does not exist.
        Assert.Equal(2, rac.Codes.Count);
        Assert.DoesNotContain(rac.Codes, code => code.Value.Contains('-', StringComparison.Ordinal));
        Assert.Equal(2, Enum.GetValues<GemResetAcknowledgement>().Length);

        // Member for member and name for name, because the half a table cannot settle is the
        // names: RAC says OK where most of GEM's tables say Accepted, and the enum follows the item.
        Assert.Equal("OK", rac.MeaningOf("0"));
        Assert.Equal("Denied", rac.MeaningOf("1"));
        Assert.Equal((byte)0, (byte)GemResetAcknowledgement.Ok);
        Assert.Equal((byte)1, (byte)GemResetAcknowledgement.Denied);
        Assert.Equal<string[]>(["Ok", "Denied"], Enum.GetNames<GemResetAcknowledgement>());

        // The family it is read into: EAC is the *AC a row does name - S2F16's, in this stream - so
        // RAC is not a lone spelling but a sibling with no row of its own. And the reading the row
        // would get without RAC agrees about the zero: an untabled *ACK is read as accepted at zero
        // here, the route ACKC2 and PRACK took above. Two witnesses for the one value a host acts on.
        Assert.True(SecsCatalog.TryGetDataItem("EAC", out var eac));
        Assert.False(eac!.IsNamedByNoMessage);
        Assert.Equal<byte[]>([2], [.. eac.Streams]);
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
        Assert.Equal((byte)7, (byte)GemHostCommandAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemRemoteCommandAcknowledgement.Other);
        Assert.Equal((byte)3, (byte)GemMultiBlockGrant.Other);
        Assert.Equal((byte)4, (byte)GemGrant.Other);

        Assert.Equal((byte)1, (byte)GemAlarmAcknowledgement.Error);
        Assert.Equal((byte)1, (byte)GemReportAcknowledgement.Error);
        Assert.Equal((byte)1, (byte)GemSpooledDataAcknowledgement.Denied);
        Assert.Equal((byte)1, (byte)GemSpoolResetAcknowledgement.Error);
    }

    [Fact(Timeout = 15_000)]
    public void The_two_items_served_from_a_second_package_agree_with_the_table_and_so_name_for_name()
    {
        // CMDA is read here for S2F22 and in Barbatos.SecsGem.ProcessJobs for S16F4 and S16F24;
        // GRANT6 here for S6F6 and in Barbatos.SecsGem.DataSets for S13F2. The repository's rule
        // is that each package asserts against the reference's own table rather than against the
        // other enum, which is what keeps the agreement transitive - so this half checks the
        // table, and a matching test in each of those packages checks the same table from its
        // side.
        Assert.True(SecsCatalog.TryGetDataItem("CMDA", out var cmda));
        Assert.Equal("Command performed / completed", cmda!.Codes[0].Meaning);
        Assert.Equal("Command does not exist", cmda.Codes[1].Meaning);
        Assert.Equal("Cannot perform now", cmda.Codes[2].Meaning);
        Assert.Equal("3-63", cmda.Codes[^1].Value);

        Assert.True(SecsCatalog.TryGetDataItem("GRANT6", out var grant));
        Assert.Equal("OK, permission granted", grant!.Codes[0].Meaning);
        Assert.Equal("Busy, try again", grant.Codes[1].Meaning);
        Assert.Equal("Not interested / no space", grant.Codes[2].Meaning);
        Assert.Equal("3-63", grant.Codes[^1].Value);

        // The member names are deliberately the other package's, which is the one thing a table
        // cannot say. Ok rather than Granted, to match DataSetGrant exactly: two enums for one
        // item that disagree on a name are a trap for anybody reading both.
        Assert.Equal<string[]>(
            ["Ok", "Busy", "NoSpace", "Other"],
            Enum.GetNames<GemMultiBlockGrant>());

        Assert.Equal<string[]>(
            ["Performed", "DoesNotExist", "CannotPerformNow", "Other"],
            Enum.GetNames<GemRemoteCommandAcknowledgement>());

        // And GRANT6 is not GRANT, which four packages here read: it names one code fewer and
        // reserves from one code lower, so a catch-all copied across would read a machine's
        // reserved 3 as a refusal it never made. This package reads *both* now, which is what the
        // stream 2 chapter changed: GRANT6 at S6F6 and GRANT at S2F2 and S2F40, two enums in one
        // assembly, so the distinction has stopped being somebody else's problem.
        Assert.True(SecsCatalog.TryGetDataItem("GRANT", out var elder));
        Assert.Equal(5, elder!.Codes.Count);
        Assert.Equal("4-63", elder.Codes[^1].Value);
        Assert.Equal(4, grant.Codes.Count);

        // GRANT's fourth reader, after Material, ControlPrograms and ItemTransfer. Against the
        // reference's own table, which is what makes the agreement transitive across four
        // packages rather than a chain of three comparisons.
        Assert.Equal("OK, will accept", elder.Codes[0].Meaning);
        Assert.Equal("Busy, try again", elder.Codes[1].Meaning);
        Assert.Equal("No space available", elder.Codes[2].Meaning);
        Assert.Equal("Duplicate identifier / invalid", elder.Codes[3].Meaning);

        // And name for name with the other three, which is the half a table cannot settle. These
        // are MaterialGrant's names exactly.
        Assert.Equal<string[]>(
            ["Accepted", "Busy", "NoSpace", "DuplicateOrInvalid", "Other"],
            Enum.GetNames<GemGrant>());

        // The two items of S2F44, which one enum reads - allowed here because the reference prints
        // one table twice. Two enums with identical members would differ only in their names.
        Assert.True(SecsCatalog.TryGetDataItem("RSPACK", out var rspack));
        Assert.True(SecsCatalog.TryGetDataItem("STRACK", out var strack));

        Assert.Equal(rspack!.Codes.Count, strack!.Codes.Count);
        Assert.Equal(rspack.Codes[0].Meaning, strack.Codes[0].Meaning);
        Assert.Equal(rspack.Codes[^1].Value, strack.Codes[^1].Value);

        Assert.Equal<string[]>(["Accepted", "Error"], Enum.GetNames<GemSpoolResetAcknowledgement>());
    }

    [Fact(Timeout = 15_000)]
    public void The_parameter_acknowledgement_starts_at_one_because_the_item_does()
    {
        // CPACK is the one acknowledgement in the reference with no code zero - S2F42's list
        // carries the parameters that were wrong - so it cannot sit in the Guarded table, whose
        // arithmetic assumes the names run from zero. This package reads it since GemHost started
        // handing S2F42's list back, and it is the third package to: Barbatos.SecsGem.Subsystems
        // reads it for S18F2 the same way, member for member and name for name, and
        // Barbatos.SecsGem.ProcessJobs reads it with a zero for S16F18, on purpose. Each asserts
        // the reference's own table, which is what keeps the three transitive.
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
        AssertHighest<GemSpooledDataAcknowledgement>(1);
        AssertHighest<GemTerminalAcknowledgement>(3);
        AssertHighest<GemProcessProgramGrant>(6);
        AssertHighest<GemProcessProgramAcknowledgement>(7);
        AssertHighest<GemHostCommandAcknowledgement>(7);
        AssertHighest<GemCommandParameterAcknowledgement>(4);
        AssertHighest<GemRemoteCommandAcknowledgement>(3);
        AssertHighest<GemMultiBlockGrant>(3);
        AssertHighest<GemReportAcknowledgement>(1);
    }

    private static void AssertHighest<T>(byte boundary)
        where T : struct, Enum
        => Assert.Equal(
            boundary,
            Enum.GetValues<T>().Max(value => Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture)));
}
