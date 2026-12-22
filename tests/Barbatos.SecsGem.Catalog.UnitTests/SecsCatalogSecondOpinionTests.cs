// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>
/// What two other implementations of SECS-II say about the rows the reference only illustrates.
/// </summary>
/// <remarks>
/// <para>
/// The catalogue has one source. Chapter 116 compared it with two that were written independently of
/// it: the <c>secsgem</c> Python package, 0.3.0, and the default SDL file in the documentation of
/// Ignition's SECS/GEM module. Between them they name 150 of the 524 rows. Neither is SEMI E5.
/// </para>
/// <para>
/// All 105 of the rows the reference <em>defines</em> that they cover are the same transaction there.
/// Of the 45 it only <em>illustrates</em>, 18 are another transaction, and those are listed here so
/// that nobody has to find them on a wire. The catalogue keeps what its source says, so a row that
/// is corrected later has to leave this list on purpose.
/// </para>
/// </remarks>
public class SecsCatalogSecondOpinionTests
{
    /// <summary>The rows both sides have a name for and mean different things by.</summary>
    private static readonly (byte Stream, byte Function, string Here, string There)[] OtherTransaction =
    [
        (3, 25, "Carrier ID Read Request", "Port Action Request"),
        (3, 26, "Carrier ID Read Acknowledge", "Port Action Acknowledge"),
        (3, 27, "Slot Map Request", "Change Access"),
        (3, 28, "Slot Map Data", "Change Access Acknowledge"),
        (5, 13, "Exception Recover Notify", "Exception Recover Request"),
        (5, 14, "Exception Recover Acknowledge", "Exception Recover Acknowledge"),
        (6, 21, "Data Cell Report Send", "Annotated Individual Report Request"),
        (6, 22, "Data Cell Report Acknowledge", "Annotated Individual Report Data"),
        (14, 9, "Object Action Request", "Create Object Request"),
        (14, 10, "Object Action Acknowledge", "Create Object Acknowledge"),
        (16, 1, "Process Job Create Request", "Multi-block Process Job Data Inquire"),
        (16, 2, "Process Job Create Acknowledge", "Multi-block Process Job Data Grant"),
        (16, 15, "Process Job Additional Material Send", "PRJobMultiCreate"),
        (16, 16, "Process Job Additional Material Acknowledge", "PRJobMultiCreate Acknowledge"),
        (16, 17, "Process Job Parameter Change Send", "PRJobDequeue"),
        (16, 18, "Process Job Parameter Change Acknowledge", "PRJobDequeue Acknowledge"),
        (16, 19, "Process Job Queue Position Request", "PRGetAllJobs"),
        (16, 20, "Process Job Queue Position Data", "PRGetAllJobs Send"),
    ];

    /// <summary>The illustrated rows that are the same transaction in both.</summary>
    private static readonly (byte Stream, byte Function)[] SameTransaction =
    [
        (2, 24), (2, 39), (2, 40), (2, 43), (2, 44), (2, 45), (2, 46), (2, 48),
        (3, 15), (3, 16), (3, 17), (3, 18),
        (5, 11), (5, 12), (5, 15), (5, 16), (5, 17), (5, 18),
        (6, 7), (6, 8), (6, 23), (6, 24),
        (12, 1), (12, 19),
        (14, 2), (14, 3), (14, 4),
    ];

    [Fact]
    public void Every_row_that_is_another_transaction_elsewhere_is_one_the_reference_only_illustrates()
    {
        Assert.Equal(18, OtherTransaction.Length);

        foreach (var (stream, function, here, _) in OtherTransaction)
        {
            Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
            Assert.Equal(here, row!.Name);
            Assert.True(row.IsRepresentative, $"{row} is a definition, so the disagreement is worth a chapter.");
        }
    }

    [Fact]
    public void The_illustrated_rows_that_could_be_checked_are_forty_five_of_four_hundred_and_five()
    {
        Assert.Equal(27, SameTransaction.Length);
        Assert.Equal(405, SecsCatalog.Messages.Count(m => m.IsRepresentative));

        Assert.All(SameTransaction, pair =>
        {
            Assert.True(SecsCatalog.TryGetMessage(pair.Stream, pair.Function, out var row));
            Assert.True(row!.IsRepresentative);
        });

        // No row on both lists, and none twice.
        var all = SameTransaction.Concat(OtherTransaction.Select(row => (row.Stream, row.Function))).ToArray();
        Assert.Equal(45, all.Length);
        Assert.Equal(45, all.Distinct().Count());
    }

    [Fact]
    public void The_exception_recovery_pair_travels_the_other_way_there()
    {
        // The same words and the opposite meaning: here the machine says it is recovering, there the
        // host asks it to. A host that sends S5F13 as a request to this library's equipment is told
        // S9F5, because the equipment declares no such primary.
        Assert.True(SecsCatalog.TryGetMessage(5, 13, out var recover));
        Assert.Equal(SecsMessageDirection.EquipmentToHost, recover!.Direction);
        Assert.DoesNotContain(((byte)5, (byte)13), Gem.GemEquipment.HandledMessages);
    }

    [Fact]
    public void The_row_refused_for_CELLNAME_is_a_plain_request_there()
    {
        // S6F21 is filed under "the field the row turns on", and what the row turns on is a name the
        // reference gives no meaning. In the other source it carries one RPTID and is the request
        // this reference puts at S6F17 - so the refusal stands, for a stronger reason than its own.
        Assert.True(SecsCatalog.TryGetMessage(6, 21, out var cell));
        Assert.Contains("CELLNAME", cell!.DataItems);
        Assert.True(SecsCatalog.TryGetMessage(6, 17, out var annotated));
        Assert.Equal("Annotated Individual Report Request", annotated!.Name);
    }
}
