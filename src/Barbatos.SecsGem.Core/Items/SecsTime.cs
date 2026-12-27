// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem;

/// <summary>Writes and reads the text SEMI E5 has for a time: <c>TIME</c>, <c>TIMESTAMP</c>, <c>STIME</c>.</summary>
/// <remarks>
/// Always in UTC. Two of the three forms cannot say which zone they are in, so a sender and a receiver
/// that mean different ones have to settle that between them.
/// </remarks>
public static class SecsTime
{
    // A DateTime counts seven decimals of a second, and more than that is not read.
    private const int Decimals = 7;

    private static readonly string[] Patterns =
    [
        "yyyyMMddHHmmssff",
        "yyMMddHHmmss",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",

        // None of E5's, and sent often enough.
        "yyyyMMddHHmmss",
    ];

    /// <summary>Writes a time.</summary>
    /// <param name="instant">The instant.</param>
    /// <param name="format">The form.</param>
    /// <returns>The text, in UTC. The extended form has thousandths of a second and ends in <c>Z</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is none of the three.</exception>
    public static string Format(DateTimeOffset instant, SecsTimeFormat format = SecsTimeFormat.Characters16)
        => instant.UtcDateTime.ToString(
            format switch
            {
                SecsTimeFormat.Characters12 => "yyMMddHHmmss",
                SecsTimeFormat.Characters16 => "yyyyMMddHHmmssff",
                SecsTimeFormat.Extended => "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "A time has one of three forms."),
            },
            CultureInfo.InvariantCulture);

    /// <summary>Reads a time in any of the three forms, and in fourteen characters, which is the sixteen without the hundredths.</summary>
    /// <param name="text">The text. Blanks around it do not count.</param>
    /// <param name="instant">The instant, in UTC.</param>
    /// <returns><see langword="false"/> when it is none of them.</returns>
    /// <remarks>
    /// One that does not say its zone is taken to be in UTC. Of twelve characters, the years 00 to 49 are
    /// this century's.
    /// </remarks>
    public static bool TryParse(string? text, out DateTimeOffset instant)
    {
        // Not a DateTime, which takes an offset that leads out of the calendar and invents a day for it.
        var isTime = DateTimeOffset.TryParseExact(
            Shorten((text ?? string.Empty).Trim()),
            Patterns,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var value);

        instant = isTime ? value.ToUniversalTime() : default;

        return isTime;
    }

    /// <summary>Drops the decimals nothing here can count. The extended form has room for eleven.</summary>
    private static string Shorten(string text)
    {
        var first = text.IndexOf('.') + 1;

        if (first == 0)
        {
            return text;
        }

        var end = first;

        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }

        return end - first > Decimals ? text.Remove(first + Decimals, end - first - Decimals) : text;
    }
}
