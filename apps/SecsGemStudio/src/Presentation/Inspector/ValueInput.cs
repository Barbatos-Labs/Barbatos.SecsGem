// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>Reads what somebody types into a field, and writes what a field holds so that it can be typed again.</summary>
/// <remarks>A dollar sign makes a variable of the scenario, and quotation marks a text of what looks like a number.</remarks>
internal static class ValueInput
{
    /// <summary>Reads what somebody typed for a field.</summary>
    /// <param name="parameter">The field.</param>
    /// <param name="typed">What it says.</param>
    /// <param name="value">What the field holds then: null, if there is nothing.</param>
    /// <returns>Whether the field takes it.</returns>
    public static bool TryRead(ParameterDefinition parameter, string typed, out ParameterValue? value)
    {
        value = null;
        var text = parameter.Kind == ParameterKind.Text ? typed : typed.Trim();

        if (text.Length == 0)
        {
            return true;
        }

        value = parameter.Kind switch
        {
            ParameterKind.Texts => new ListValue([.. text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(part => new TextValue(part))]),
            ParameterKind.StreamFunction => text.ToUpperInvariant(),
            ParameterKind.Sml or ParameterKind.Command => text,
            _ when text is ['$', _, ..] => new VariableValue(text[1..]),
            ParameterKind.Text => text,
            ParameterKind.Value => Single(text),
            ParameterKind.Event or ParameterKind.Alarm => Number(text.Split(' ')[0]),
            _ => Number(text),
        };

        return value is not null && parameter.Takes(value);
    }

    /// <summary>Writes a value so that it can be typed again.</summary>
    public static string Write(ParameterValue? value) => value switch
    {
        null => string.Empty,
        ListValue list => string.Join(", ", list.Items),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>Reads a value that says itself what it is.</summary>
    public static ParameterValue Single(string text) => text switch
    {
        ['$', _, ..] => new VariableValue(text[1..]),
        ['"', .., '"'] => text[1..^1],
        "true" => true,
        "false" => false,
        _ => Number(text) ?? text,
    };

    /// <summary>Writes a value so that <see cref="Single"/> reads the same.</summary>
    public static string WriteSingle(ParameterValue? value)
        => value is TextValue { Text: var text } && (text.Length == 0 || Single(text) is not TextValue same || same.Text != text) ? $"\"{text}\"" : value?.ToString() ?? string.Empty;

    /// <summary>Reads a number with a point or a comma in it: half of the world types the one and half the other.</summary>
    public static ParameterValue? Number(string text)
        => TryNumber(text, out var number) ? number.Value : null;

    /// <summary>Reads a number with a point or a comma in it.</summary>
    public static bool TryNumber(string? text, [NotNullWhen(true)] out decimal? number)
    {
        number = decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var read) ? read : null;
        return number is not null;
    }

    /// <summary>Writes a number as <see cref="TryNumber"/> reads it.</summary>
    public static string Write(decimal number) => number.ToString(CultureInfo.InvariantCulture);
}
