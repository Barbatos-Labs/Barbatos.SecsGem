// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>What is in a data set, on its own.</summary>
public sealed class DataSetContentTests
{
    private const int Chunk = 65_536;

    [Fact]
    public async Task A_stream_of_any_length_comes_back_as_it_was()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var length in new[] { 0, 1, Chunk - 1, Chunk, Chunk + 1, (3 * Chunk) + 7 })
        {
            var bytes = Sets.Pattern(length);
            using var source = new MemoryStream(bytes);
            using var destination = new MemoryStream();

            var content = await DataSetContent.ReadFromAsync(source, token);
            await content.WriteToAsync(destination, token);

            Assert.Equal(length, content.Length);
            Assert.Equal(DataSetRecordType.Stream, content.RecordType);
            Assert.Equal(0, content.RecordCount);
            Assert.Equal(0, content.RecordLength);
            Assert.Equal(bytes, content.Bytes());
            Assert.Equal(bytes, DataSetContent.From(bytes).Bytes());
            Assert.Equal(bytes, destination.ToArray());
            Assert.All(content.Chunks, static chunk => Assert.InRange(chunk.Length, 1, Chunk));
        }
    }

    [Fact]
    public void It_owns_its_bytes()
    {
        byte[] bytes = [1, 2, 3];
        var stream = DataSetContent.From(bytes);
        var records = DataSetContent.FromRecords([bytes.AsMemory()]);

        bytes[0] = 9;

        Assert.Equal([1, 2, 3], stream.Bytes());
        Assert.Equal([1, 2, 3], records.Bytes());
    }

    [Fact]
    public void Records_keep_their_boundaries()
    {
        var content = DataSetContent.FromRecords(["ệ first", "", "third"]);

        Assert.Equal(DataSetRecordType.Discrete, content.RecordType);
        Assert.Equal(["ệ first", "", "third"], content.RecordTexts());
        Assert.Equal(3, content.RecordCount);
        Assert.Equal(9, content.RecordLength);
        Assert.Equal(14, content.Length);
        Assert.Equal("ệ firstthird", content.GetText());
        Assert.Equal([9, 0, 5], [content.GetRecordLength(0), content.GetRecordLength(1), content.GetRecordLength(2)]);
        Assert.Equal("14 byte(s) in 3 record(s)", content.ToString());
        Assert.Equal("3 byte(s)", DataSetContent.FromText("abc").ToString());
    }

    [Fact]
    public void A_record_across_chunks_is_whole()
    {
        int[] lengths = [Chunk - 10, 30, (2 * Chunk) + 5, 0, 7];
        var content = Sets.LargeRecords("A", lengths).Content;
        var all = Sets.Pattern(lengths.Sum());
        var at = 0;

        for (var i = 0; i < lengths.Length; i++)
        {
            var record = new byte[lengths[i] + 2];
            content.CopyRecordTo(i, record);

            // The room that is left over is not touched, though there are more records.
            Assert.Equal([.. all.AsSpan(at, lengths[i]), 0, 0], record);
            at += lengths[i];
        }
    }

    [Fact]
    public void No_records_is_not_a_stream()
    {
        var content = DataSetContent.FromRecords(Array.Empty<string>());

        Assert.Equal(DataSetRecordType.Discrete, content.RecordType);
        Assert.Equal(0, content.RecordCount);
        Assert.Equal(DataSetRecordType.Stream, DataSetContent.Empty.RecordType);
    }

    [Fact]
    public void What_does_not_fit_or_is_not_there_throws()
    {
        var content = DataSetContent.FromRecords(["ab", "c"]);

        Assert.Throws<ArgumentException>("destination", () => content.CopyTo(new byte[2]));
        Assert.Throws<ArgumentException>("destination", () => content.CopyRecordTo(0, new byte[1]));
        Assert.Throws<ArgumentOutOfRangeException>("index", () => content.GetRecordLength(2));
        Assert.Throws<ArgumentOutOfRangeException>("index", () => content.GetRecordText(-1));
        Assert.Throws<ArgumentOutOfRangeException>("index", static () => DataSetContent.FromText("a").GetRecordLength(0));
        Assert.Throws<ArgumentNullException>("text", static () => DataSetContent.FromText(null!));
        Assert.Throws<ArgumentNullException>("records", static () => DataSetContent.FromRecords((IEnumerable<string>)null!));
    }

    [Fact]
    public void Options_refuse_what_makes_no_sense()
    {
        var options = new DataSetOptions();

        Assert.Throws<ArgumentOutOfRangeException>(() => options.ReadLength = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumReadLength = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumReadLength = 65_537);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumLength = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumOpen = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumOpenPerDataSet = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.OpenTimeout = TimeSpan.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaximumRetries = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.RetryDelay = TimeSpan.FromTicks(-1));
    }
}
