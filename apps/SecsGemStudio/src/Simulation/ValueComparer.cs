// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>How two values compare that may have come from a machine and from a field.</summary>
/// <remarks>
/// A machine says 4 as a number and another as a text, and whoever writes a check has the number in mind. So
/// two that both read as numbers compare as numbers, and any others as texts, letter by letter.
/// </remarks>
internal static class ValueComparer
{
    public static bool AreEqual(ParameterValue left, ParameterValue right) => Compare(left, right) == 0;

    public static bool Holds(ParameterValue left, string comparison, ParameterValue right)
    {
        var order = Compare(left, right);

        return comparison switch
        {
            "=" => order == 0,
            "!=" => order != 0,
            "<" => order < 0,
            "<=" => order <= 0,
            ">" => order > 0,
            ">=" => order >= 0,
            _ => throw new ArgumentOutOfRangeException(nameof(comparison), comparison, "There is no such comparison."),
        };
    }

    /// <summary>Reads a condition, or gives nothing if it is none.</summary>
    public static bool? IsTrue(ParameterValue value) => value switch
    {
        FlagValue flag => flag.Flag,
        NumberValue number => number.Number != 0,
        TextValue text when bool.TryParse(text.Text, out var flag) => flag,
        TextValue text when Number(text) is { } number => number != 0,
        _ => null,
    };

    private static int Compare(ParameterValue left, ParameterValue right)
        => Number(left) is { } one && Number(right) is { } other
            ? one.CompareTo(other)
            : string.CompareOrdinal(left.ToString(), right.ToString());

    private static decimal? Number(ParameterValue value) => value switch
    {
        NumberValue number => number.Number,
        TextValue text when decimal.TryParse(text.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
        _ => null,
    };
}
