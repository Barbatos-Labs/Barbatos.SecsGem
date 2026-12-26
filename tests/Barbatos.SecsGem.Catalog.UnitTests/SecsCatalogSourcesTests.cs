// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>
/// Which rows more than one source prints, and the rows the catalogue used to have wrong.
/// </summary>
/// <remarks>
/// For a hundred and sixteen chapters this catalogue was one web page, and every measure of it asked
/// how that page agreed with itself. It did, and it was wrong: 289 of its 383 illustrated rows named
/// another transaction than the one the number carries. <see cref="SecsMessageInfo.IsConfirmed"/> is
/// the question that was missing.
/// </remarks>
public class SecsCatalogSourcesTests
{
    [Fact]
    public void A_second_source_prints_this_many_rows_of_each_stream()
    {
        var confirmed = SecsCatalog.Streams.ToDictionary(stream => stream.Number, stream => stream.ConfirmedCount);

        Assert.Equal(
            new Dictionary<byte, int>
            {
                [1] = 22, [2] = 64, [3] = 36, [4] = 25, [5] = 18, [6] = 30, [7] = 43, [8] = 4, [9] = 7,
                [10] = 9, [12] = 19, [13] = 16, [14] = 28, [15] = 53, [16] = 28, [17] = 14, [18] = 16,
                [19] = 19, [20] = 32, [21] = 18,
            },
            confirmed);

        Assert.Equal(501, SecsCatalog.Messages.Count(message => message.IsConfirmed));
    }

    [Fact]
    public void The_rows_nobody_confirms_are_the_thirteen_the_README_explains()
    {
        var unconfirmed = SecsCatalog.Messages
            .Where(message => !message.IsConfirmed)
            .Select(message => $"S{message.Stream}F{message.Function}")
            .ToArray();

        Assert.Equal(
            [
                "S1F6", "S1F8", "S4F27", "S4F33", "S7F22", "S15F18", "S16F13", "S16F14",
                "S19F13", "S20F13", "S20F30", "S21F19", "S21F20",
            ],
            unconfirmed);

        var readme = Readme();
        var table = readme[readme.IndexOf("**The thirteen rows", StringComparison.Ordinal)..];
        table = table[..table.IndexOf("Seven bodies", StringComparison.Ordinal)];

        Assert.Equal(
            unconfirmed.Order(StringComparer.Ordinal),
            Regex.Matches(table, @"^\| (`S[^|]*) \|", RegexOptions.Multiline)
                .SelectMany(row => Regex.Matches(row.Groups[1].Value, @"S\d+F\d+"))
                .Select(name => name.Value)
                .Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(3, 9, "{MID,EMID}")]
    [InlineData(4, 27, "{EQNAME,{TRLINK,TRPORT,TROBJNAME,TROBJTYPE,TRROLE,TRPTNR,TRPTPORT,TRDIR,TRTYPE,TRLOCATION,[?]}}")]
    [InlineData(13, 1, "{DSNAME}")]
    [InlineData(13, 2, "{DSNAME,ACKC13}")]
    [InlineData(13, 7, "{HANDLE}")]
    [InlineData(21, 3, "{ITEMTYPE,ITEMID,ITEMLENGTH,ITEMVERSION,{*ITEMPART}}")]
    [InlineData(21, 12, "{ITEMACK,ITEMTYPE,{*{ITEMID,ITEMACK,ITEMERROR}}}")]
    public void The_bodies_the_second_source_corrected_are_the_corrected_ones(byte stream, byte function, string body)
    {
        Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
        Assert.Equal(body, row!.Body.ToString());
    }

    [Theory]
    [InlineData(18, 2, "{TARGETID,SSACK,{*ATTRDATA},{*STATUS}}")]
    [InlineData(18, 4, "{TARGETID,SSACK,{*STATUS}}")]
    [InlineData(18, 16, "{TARGETID,SSACK,MID,{*STATUS},{*CONDITION}}")]
    [InlineData(20, 25, "{OBJID,OBJTYPE,{*MAXNUMBER},MAXTIME,PRCPREEXECHK}")]
    public void A_list_the_source_gives_a_name_of_its_own_is_written_as_the_list_it_is(
        byte stream,
        byte function,
        string body)
    {
        // As a bare item the position was only known to be a list; what may be in it was not checked.
        Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
        Assert.Equal(body, row!.Body.ToString());
    }

    [Fact]
    public void A_job_pauses_at_a_list_of_events_and_not_at_one()
    {
        foreach (var function in new byte[] { 11, 15 })
        {
            Assert.True(SecsCatalog.TryGetMessage(16, function, out var row));
            Assert.Contains("PRPROCESSSTART,{*PRPAUSEEVENTID}}", row!.Body.ToString(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("PTN", SecsFormat.U1)]
    [InlineData("PTN", SecsFormat.Binary)]
    [InlineData("PGRPACTION", SecsFormat.ASCII)]
    [InlineData("CMDA", SecsFormat.Binary)]
    [InlineData("CEPACK", SecsFormat.Binary)]
    [InlineData("CSAACK", SecsFormat.U1)]
    [InlineData("SPAACK", SecsFormat.U1)]
    [InlineData("CCODE", SecsFormat.ASCII)]
    public void Where_the_sources_give_an_item_two_formats_both_are_allowed(string item, SecsFormat format)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
        Assert.Contains(format, defined!.Formats);
    }

    [Theory]
    [InlineData(6, 9, "Formatted Variable Send", "{PFCD,DATAID,CEID,{*{DSID,{*DVVAL}}}}")]
    [InlineData(14, 5, "GetType Request", "OBJSPEC")]
    [InlineData(16, 11, "PRJobCreateEnh", null)]
    [InlineData(16, 17, "PRJobDequeue", "{*PRJOBID}")]
    [InlineData(16, 19, "PRGetAllJobs", "")]
    [InlineData(16, 21, "PRGetSpace", "")]
    [InlineData(3, 17, "Carrier Action Request", null)]
    [InlineData(3, 27, "Change Access", "{ACCESSMODE,{*PTN}}")]
    [InlineData(7, 7, "Process Program ID Request", "MID")]
    public void The_rows_that_used_to_name_another_transaction_name_this_one(
        byte stream,
        byte function,
        string name,
        string? body)
    {
        Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
        Assert.Equal(name, row!.Name);

        if (body is not null)
        {
            Assert.Equal(body, row.Body.ToString());
        }
    }

    [Theory]
    [InlineData("EAC", "3", "Denied, at least one constant out of range")]
    [InlineData("OBJACK", "0", "Successful")]
    [InlineData("LVACK", "4", "Limit value error, see LIMITACK")]
    [InlineData("LIMITACK", "2", "UPPERDB above LIMITMAX")]
    [InlineData("VLAACK", "1", "Limit attribute definition error")]
    [InlineData("STRACK", "4", "Secondary function specified")]
    [InlineData("TIAACK", "4", "Unknown SVID")]
    [InlineData("GRNT1", "5", "Material ID not found")]
    [InlineData("ACCESSMODE", "0", "Manual")]
    [InlineData("CTLJOBCMD", "8", "Head of queue")]
    [InlineData("PRSTATE", "9", "Aborting")]
    [InlineData("ACKC13", "9", "Handle in use")]
    [InlineData("TRJOBMS", "2", "Transfer job complete")]
    public void A_table_two_sources_agree_on_says_so(string item, string value, string meaning)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
        Assert.True(defined!.AreCodesConfirmed);
        Assert.Equal(meaning, defined.MeaningOf(value));
    }

    [Theory]
    [InlineData("RMACK", "3", "Will be performed, completion signalled later")]
    [InlineData("RPMACK", "2", "Cannot perform now")]
    [InlineData("SVCACK", "1", "Service does not exist")]
    [InlineData("ITEMACK", "13", "Error not specified")]
    [InlineData("ITEMACK", "32", "Try again")]
    [InlineData("ACKC15", "2", "Data set name not found")]
    [InlineData("WRACK", "1", "Full")]
    [InlineData("HOCANCELACK", "2", "Rejected, the handoff has started")]
    [InlineData("ITEMTYPESUPPORT", "bit 3 = 1", "S21F5 is accepted")]
    public void A_refusal_only_one_source_names_is_in_the_table_and_not_confirmed(
        string item,
        string value,
        string meaning)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
        Assert.Equal(meaning, defined!.MeaningOf(value));
        Assert.False(defined.AreCodesConfirmed);
    }

    [Fact]
    public void A_table_nothing_could_be_found_to_hold_against_says_that_too()
    {
        foreach (var name in new[] { "RMACK", "RPMACK", "SVCACK", "ITEMACK", "ACKC15", "RIC" })
        {
            Assert.True(SecsCatalog.TryGetDataItem(name, out var item), name);
            Assert.True(item!.IsCoded, name);
            Assert.False(item.AreCodesConfirmed, name);
        }
    }

    [Fact]
    public void The_README_repeats_the_catalogues_own_figures()
    {
        // The prose states them and nothing else would notice them going stale.
        var readme = Regex.Replace(Readme(), @"\s+", " ");

        void States(string pattern, int expected)
        {
            var match = Regex.Match(readme, pattern);
            Assert.True(match.Success, $"The README no longer says '{pattern}'.");
            Assert.Equal(expected, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
        }

        States(@"(\d+) messages across", SecsCatalog.Messages.Count);
        States(@"across (\d+) streams", SecsCatalog.Streams.Count);
        States(@"(\d+) data items", SecsCatalog.DataItems.Count);
        States(@"(\d+) of the messages are confirmed", SecsCatalog.Messages.Count(m => m.IsConfirmed));
        States(@"(\d+) of the items have a table of values", SecsCatalog.DataItems.Count(i => i.IsCoded));
        States(@"(\d+) of those tables are confirmed", SecsCatalog.DataItems.Count(i => i.AreCodesConfirmed));

        foreach (var stream in SecsCatalog.Streams)
        {
            States($@"\| S{stream.Number} [^|]*\| \d+ \| (\d+) \|", stream.ConfirmedCount);
            States($@"\| S{stream.Number} [^|]*\| (\d+) \|", stream.Messages.Count);
        }
    }

    private static string Readme()
    {
        var root = AppContext.BaseDirectory;

        while (!File.Exists(Path.Combine(root, "Barbatos.SecsGem.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("no repository root");
        }

        return File.ReadAllText(Path.Combine(root, "src", "Barbatos.SecsGem.Catalog", "README.md"))
            .ReplaceLineEndings("\n");
    }
}
