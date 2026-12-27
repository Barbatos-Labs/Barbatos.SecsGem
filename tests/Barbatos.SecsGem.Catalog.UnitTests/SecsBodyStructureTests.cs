// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>The body structures, and what holding a real body against one reports.</summary>
public class SecsBodyStructureTests
{
    private static SecsMessageInfo Row(byte stream, byte function)
    {
        Assert.True(SecsCatalog.TryGetMessage(stream, function, out var info));
        return info!;
    }

    private static string? Check(byte stream, byte function, SecsItem? body)
        => Row(stream, function).Body.FindMismatch(body);

    [Fact]
    public void A_structure_is_a_tree_of_named_positions()
    {
        var body = Row(6, 11).Body;

        Assert.Equal("{DATAID,CEID,{*{RPTID,{*V}}}}", body.ToString());
        Assert.Equal(SecsBodyNodeKind.List, body.Kind);
        Assert.Equal(3, body.Children.Count);
        Assert.Equal(3, body.RequiredCount);

        Assert.Equal(SecsBodyNodeKind.Item, body.Children[0].Kind);
        Assert.Equal("DATAID", body.Children[0].ItemName);

        var reports = body.Children[2];
        Assert.Equal(SecsBodyNodeKind.Repeat, reports.Kind);
        Assert.Null(reports.ItemName);
        Assert.Equal("{RPTID,{*V}}", Assert.Single(reports.Children).ToString());

        Assert.Equal<string[]>(["DATAID", "CEID", "RPTID", "V"], [.. Row(6, 11).DataItems]);
    }

    [Fact]
    public void Every_structure_in_the_data_file_reads_back_as_it_was_written()
    {
        // The parser and the writer are the two halves of one notation; the file is the witness.
        using var stream = typeof(SecsCatalog).Assembly
            .GetManifestResourceStream("Barbatos.SecsGem.Catalog.secs2-catalog.txt")!;
        using var reader = new StreamReader(stream);

        var checkedRows = 0;

        // By lines, whichever way a checkout has ended them.
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split('|');

            if (fields.Length == 8
                && byte.TryParse(fields[0], out var s)
                && byte.TryParse(fields[1], out var f)
                && fields[4] is "P" or "S")
            {
                Assert.Equal(fields[7], Row(byte.Parse(fields[0]), byte.Parse(fields[1])).Body.ToString());
                checkedRows++;
            }
        }

        Assert.Equal(SecsCatalog.Messages.Count, checkedRows);
    }

    [Fact]
    public void A_body_built_as_the_row_says_has_no_mismatch()
    {
        using var report = new SecsMessage(6, 11, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1),
                SecsItem.U4(100),
                SecsItem.L(SecsItem.L(SecsItem.U4(7), SecsItem.L(SecsItem.F8(1.5), SecsItem.A("LOT")))))
        };

        Assert.Null(Row(6, 11).FindMismatch(report));
        Assert.Null(Check(6, 12, SecsItem.B(0)));
        Assert.Null(Check(1, 1, null));
    }

    [Fact]
    public void A_mismatch_names_the_position_it_is_at()
    {
        // The third report's identifier is a list: 3 is the report list, 1 the report, 1 its RPTID.
        var body = SecsItem.L(
            SecsItem.U4(1),
            SecsItem.U4(100),
            SecsItem.L(SecsItem.L(SecsItem.F8(7), SecsItem.L())));

        var mismatch = Check(6, 11, body);

        Assert.Equal("item 3.1.1 is RPTID, which no F8 can carry", mismatch);
    }

    [Fact]
    public void A_missing_or_an_extra_layer_is_what_this_is_for()
    {
        // One flat list of values against one list per report: the mistake two ends of one library
        // agree about, because both make it.
        var flat = SecsItem.L(SecsItem.U4(1), SecsItem.U4(100), SecsItem.L(SecsItem.U4(7)));
        Assert.Equal("item 3.1 is a U4 where the list {RPTID,{*V}} belongs", Check(6, 11, flat));

        var wrapped = SecsItem.L(SecsItem.B(0));
        Assert.Equal("the body is ACKC6, which no L can carry", Check(6, 12, wrapped));

        var trace = SecsItem.L(
            SecsItem.A("T1"),
            SecsItem.U4(1),
            SecsItem.A("2026010100000000"),
            SecsItem.L(SecsItem.U4(5)));
        Assert.Null(Check(6, 1, trace));
    }

    [Fact]
    public void A_list_of_the_wrong_length_is_reported_with_the_layout_it_should_have()
    {
        var mismatch = Check(10, 3, SecsItem.L(SecsItem.B(0)));

        Assert.Equal("the body is a list of 1 where {TID,TEXT} belongs", mismatch);

        // One too many is the other way to be wrong, and every element that is there fits.
        Assert.Equal(
            "the body is a list of 3 where {TID,TEXT} belongs",
            Check(10, 3, SecsItem.L(SecsItem.B(0), SecsItem.A("one"), SecsItem.A("two"))));
    }

    [Fact]
    public void Every_element_of_a_repeated_list_is_read_and_not_only_the_first()
    {
        var mismatch = Check(
            2,
            33,
            SecsItem.L(
                SecsItem.U4(1),
                SecsItem.L(
                    SecsItem.L(SecsItem.U4(100), SecsItem.L(SecsItem.U4(1))),
                    SecsItem.U4(200))));

        Assert.Equal("item 2.2 is a U4 where the list {RPTID,{*VID}} belongs", mismatch);
    }

    [Fact]
    public void A_header_only_message_has_no_body_and_the_others_do()
    {
        Assert.Equal("the message is header-only and carries a body", Check(1, 1, SecsItem.L()));
        Assert.Equal("the message has no body where ACKC6 belongs", Check(6, 12, null));
    }

    [Fact]
    public void Nothing_here_is_accepted_wherever_it_stands()
    {
        // E5's own convention: the host's S1F13, the unknown identifier's value, every one of them.
        Assert.Null(Check(1, 13, SecsItem.L()));
        Assert.Null(Check(1, 3, SecsItem.L()));
        Assert.Null(Check(1, 4, SecsItem.L(SecsItem.L(), SecsItem.U4(1))));
        Assert.Null(Check(7, 6, SecsItem.L()));
    }

    [Fact]
    public void Text_may_be_JIS_8_wherever_it_may_be_ASCII()
    {
        Assert.Null(Check(1, 2, SecsItem.L(SecsItem.J("M"), SecsItem.J("1"))));
        Assert.NotNull(Check(1, 2, SecsItem.L(SecsItem.U4(1), SecsItem.A("1"))));
    }

    [Fact]
    public void A_position_with_two_layouts_takes_either_and_nothing_else()
    {
        static SecsItem Job(SecsItem material) => SecsItem.L(
            SecsItem.U4(1),
            SecsItem.A("PJ1"),
            SecsItem.B(13),
            material,
            SecsItem.L(SecsItem.U1(1), SecsItem.A("RECIPE"), SecsItem.L()),
            SecsItem.Boolean(true),
            SecsItem.L());

        var row = Row(16, 11);
        Assert.Contains(row.Body.Children, child => child.Kind == SecsBodyNodeKind.Choice);

        Assert.Null(row.Body.FindMismatch(Job(SecsItem.L(
            SecsItem.L(SecsItem.A("CARRIER"), SecsItem.L(SecsItem.U1(1), SecsItem.U1(2)))))));
        Assert.Null(row.Body.FindMismatch(Job(SecsItem.L(SecsItem.A("W1"), SecsItem.A("W2")))));

        Assert.StartsWith(
            "item 4.1",
            row.Body.FindMismatch(Job(SecsItem.L(SecsItem.F8(1)))),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Trailing_entries_in_brackets_may_be_left_out()
    {
        var modify = Row(15, 41).Body.Children[4];

        Assert.Equal(7, modify.Children.Count);
        Assert.Equal(1, modify.RequiredCount);
        Assert.StartsWith("{RCPID,[RCPNEWID]", modify.ToString(), StringComparison.Ordinal);

        Assert.Null(modify.FindMismatch(SecsItem.L(SecsItem.A("R"))));
        Assert.Null(modify.FindMismatch(SecsItem.L(SecsItem.A("R"), SecsItem.A("S"))));
        Assert.NotNull(modify.FindMismatch(SecsItem.L(Enumerable.Repeat(SecsItem.A("R"), 8).ToArray())));
    }

    [Fact]
    public void A_layout_the_standard_leaves_open_takes_anything()
    {
        foreach (var (stream, function) in new (byte, byte)[] { (1, 6), (1, 8), (16, 13), (16, 14) })
        {
            Assert.Equal(SecsBodyNodeKind.Open, Row(stream, function).Body.Kind);
            Assert.Equal("?", Row(stream, function).Body.ToString());
            Assert.Null(Check(stream, function, SecsItem.L(SecsItem.F4(1))));
            Assert.Null(Check(stream, function, null));
        }
    }

    [Fact]
    public void A_message_can_only_be_held_against_its_own_row()
    {
        using var message = new SecsMessage(6, 12);

        var thrown = Assert.Throws<ArgumentException>(() => Row(6, 11).FindMismatch(message));

        Assert.Contains("S6F12", thrown.Message, StringComparison.Ordinal);
    }
}
