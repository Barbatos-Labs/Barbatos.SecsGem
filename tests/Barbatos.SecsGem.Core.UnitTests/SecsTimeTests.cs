// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Core.UnitTests;

/// <summary>The three forms of a time, written and read.</summary>
public sealed class SecsTimeTests
{
    private static readonly DateTimeOffset Instant = new DateTimeOffset(2026, 12, 27, 6, 5, 4, TimeSpan.FromHours(7)).AddTicks(1_239_999);

    [Theory]
    [InlineData(SecsTimeFormat.Characters12, "261226230504")]
    [InlineData(SecsTimeFormat.Characters16, "2026122623050412")]
    [InlineData(SecsTimeFormat.Extended, "2026-12-26T23:05:04.123Z")]
    public void Each_form_is_written_in_UTC(SecsTimeFormat format, string expected)
    {
        Assert.Equal(expected, SecsTime.Format(Instant, format));
        Assert.True(SecsTime.TryParse(expected, out var read));
        Assert.Equal(TimeSpan.Zero, read.Offset);
        Assert.Equal(expected, SecsTime.Format(read, format));
    }

    [Fact]
    public void Sixteen_characters_unless_somebody_says_otherwise_and_no_fourth_form()
    {
        Assert.Equal("2026122623050412", SecsTime.Format(Instant));
        Assert.Throws<ArgumentOutOfRangeException>(static () => SecsTime.Format(Instant, (SecsTimeFormat)3));
        Assert.Equal((0, 1, 2), ((int)SecsTimeFormat.Characters12, (int)SecsTimeFormat.Characters16, (int)SecsTimeFormat.Extended));
    }

    [Theory]
    [InlineData("2026122701020345", "2026-12-27T01:02:03.45")]
    [InlineData("  20261227010203  ", "2026-12-27T01:02:03")]
    [InlineData("261227010203", "2026-12-27T01:02:03")]
    [InlineData("491231235959", "2049-12-31T23:59:59")]
    [InlineData("500101000000", "1950-01-01T00:00:00")]
    [InlineData("2026-12-27T01:02:03.4Z", "2026-12-27T01:02:03.4")]
    [InlineData("2026-12-27T01:02:03Z", "2026-12-27T01:02:03")]
    [InlineData("2026-12-27T01:02:03.4+07:00", "2026-12-26T18:02:03.4")]
    [InlineData("2026-12-27T23:02:03.4-05:30", "2026-12-28T04:32:03.4")]
    [InlineData("2026-12-27T01:02:03.4", "2026-12-27T01:02:03.4")]
    [InlineData("2026-12-27T01:02:03.12345678901Z", "2026-12-27T01:02:03.1234567")]
    [InlineData("2026-12-27T01:02:03.999999+07:00", "2026-12-26T18:02:03.999999")]
    public void What_it_reads(string text, string expected)
    {
        Assert.True(SecsTime.TryParse(text, out var instant));
        Assert.Equal(
            DateTime.Parse(expected, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
            instant.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, instant.Offset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("now")]
    [InlineData("20261327010203")]
    [InlineData("2026122701020")]
    [InlineData("2026-12-27")]
    [InlineData("2026-12-27 01:02:03Z")]
    [InlineData("2026-12-27T25:02:03.4Z")]
    [InlineData("2026-12-27T01:02:03.4Zulu")]
    [InlineData("0001-01-01T00:00:00.0+07:00")]
    [InlineData("27/12/2026")]
    public void What_it_does_not(string? text)
    {
        Assert.False(SecsTime.TryParse(text, out var instant));
        Assert.Equal(default, instant);
    }

    [Fact]
    public void The_culture_of_the_machine_has_no_say()
    {
        var before = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            Assert.Equal("2026-12-26T23:05:04.123Z", SecsTime.Format(Instant, SecsTimeFormat.Extended));
            Assert.True(SecsTime.TryParse("261226230504", out var instant));
            Assert.Equal(2026, instant.Year);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
