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
                [1] = 16, [2] = 34, [3] = 8, [4] = 0, [5] = 18, [6] = 16, [7] = 14, [8] = 0, [9] = 7,
                [10] = 4, [12] = 19, [13] = 0, [14] = 6, [15] = 0, [16] = 8, [17] = 0, [18] = 0,
                [19] = 0, [20] = 0, [21] = 0,
            },
            confirmed);

        Assert.Equal(150, SecsCatalog.Messages.Count(message => message.IsConfirmed));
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
    public void A_table_two_sources_agree_on_says_so(string item, string value, string meaning)
    {
        Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));
        Assert.True(defined!.AreCodesConfirmed);
        Assert.Equal(meaning, defined.MeaningOf(value));
    }

    [Fact]
    public void A_table_nothing_could_be_found_to_hold_against_says_that_too()
    {
        foreach (var name in new[] { "CTLJOBCMD", "PRSTATE", "RMACK", "ACKC13", "TRJOBMS" })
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
        var root = AppContext.BaseDirectory;

        while (!File.Exists(Path.Combine(root, "Barbatos.SecsGem.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("no repository root");
        }

        var readme = Regex.Replace(
            File.ReadAllText(Path.Combine(root, "src", "Barbatos.SecsGem.Catalog", "README.md")),
            @"\s+",
            " ");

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
}
