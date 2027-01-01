// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Barbatos.SecsGemStudio.Domain.Production;

/// <summary>How the lots of something are numbered: <c>L{date:yyMMdd}-{number:0000}</c>.</summary>
/// <remarks>What is in braces is filled in, and all the rest stays as it is.</remarks>
public static partial class CodePattern
{
    /// <summary>The number that goes up. Without it all codes would be the same.</summary>
    public const string Number = "number";

    /// <summary>The day on which the run began, on the clock of the run.</summary>
    public const string Date = "date";

    /// <summary>The identifier of the product, in capitals.</summary>
    public const string Product = "product";

    /// <summary>The code of the lot, for what is numbered within one.</summary>
    public const string Lot = "lot.id";

    /// <summary>How long a code may be. More does not go onto a chip, and hardly into a report.</summary>
    public const int MostLetters = 60;

    /// <summary>Gets what a pattern may look like, as a sentence.</summary>
    /// <param name="hasLot">Whether it numbers something within a lot.</param>
    public static string Rule(bool hasLot)
        => $"up to {MostLetters} letters with {{number:0000}} in them, and with {{date:yyMMdd}}{(hasLot ? ", {product} and {lot.id}" : " and {product}")} if somebody wants them";

    /// <summary>Asks whether a text numbers something.</summary>
    /// <param name="pattern">The text.</param>
    /// <param name="hasLot">Whether it numbers something within a lot.</param>
    public static bool IsValid(string pattern, bool hasLot = false)
    {
        var hasNumber = false;

        foreach (Match blank in Blank().Matches(pattern))
        {
            var (name, format) = (blank.Groups[1].Value, blank.Groups[2].Value);

            switch (name)
            {
                case Number when format.All(letter => letter == '0'):
                    hasNumber = true;
                    break;
                case Date when Days().IsMatch(format):
                case Product when format.Length == 0:
                case Lot when hasLot && format.Length == 0:
                    break;
                default:
                    return false;
            }
        }

        var written = Blank().Replace(pattern, string.Empty);
        return hasNumber && pattern.Length <= MostLetters && !written.Any(letter => letter is '{' or '}' || char.IsControl(letter));
    }

    /// <summary>Makes one code.</summary>
    /// <param name="pattern">The pattern. One that is not valid stays as it is where it is not.</param>
    /// <param name="number">Which one it is, from one.</param>
    /// <param name="day">The day.</param>
    /// <param name="product">The product.</param>
    /// <param name="lot">The code of the lot it is in, or nothing.</param>
    public static string Fill(string pattern, long number, DateTimeOffset day, Id<Product> product, string? lot = null) => Blank().Replace(pattern, blank =>
    {
        var format = blank.Groups[2].Value;

        return blank.Groups[1].Value switch
        {
            Number => number.ToString(format.Length == 0 ? "0" : format, CultureInfo.InvariantCulture),

            // One letter alone would be a whole format of its own to .NET.
            Date when Days().IsMatch(format) => day.ToString(format.Length switch { 0 => "yyMMdd", 1 => "%" + format, _ => format }, CultureInfo.InvariantCulture),
            Product => product.Value.ToUpperInvariant(),
            Lot when lot is not null => lot,
            _ => blank.Value,
        };
    });

    [GeneratedRegex(@"\{([a-z]+(?:\.[a-z]+)?)(?::([^{}]*))?\}", RegexOptions.CultureInvariant)]
    private static partial Regex Blank();

    [GeneratedRegex("^[yMdHm._-]{0,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex Days();
}
