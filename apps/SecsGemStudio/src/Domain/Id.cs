// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>Names one thing in a project for good, while what people call it may change.</summary>
/// <remarks>
/// Small letters, digits and hyphens, because it is the name of a file as well: one that differs only in the
/// case would be the same file on Windows and another one on Linux. For the same reason the names that Windows
/// keeps for devices are refused, and nothing that could lead out of the folder is a letter here.
/// </remarks>
/// <typeparam name="TOwner">What it names. A link's cannot be given where a node's is asked for.</typeparam>
public readonly record struct Id<TOwner> : IComparable<Id<TOwner>>
{
    /// <summary>How long one may be.</summary>
    public const int MaxLength = 64;

    private readonly string? _value;

    /// <summary>Makes one.</summary>
    /// <exception cref="ArgumentException">The text cannot be one.</exception>
    public Id(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"'{value}' is not an identifier: {Rule}", nameof(value));
        }

        _value = value;
    }

    /// <summary>Gets what one may look like, as a sentence.</summary>
    public static string Rule => $"1 to {MaxLength} small letters, digits and hyphens, with no hyphen at either end.";

    /// <summary>Gets the text. It is empty for the one that names nothing.</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>Asks whether a text can be one.</summary>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (value is not { Length: > 0 and <= MaxLength } || value[0] == '-' || value[^1] == '-')
        {
            return false;
        }

        foreach (var letter in value)
        {
            if (letter is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
            {
                return false;
            }
        }

        return !IsDevice(value);
    }

    /// <summary>Reads one.</summary>
    public static bool TryParse([NotNullWhen(true)] string? value, out Id<TOwner> id)
    {
        id = IsValid(value) ? new Id<TOwner>(value) : default;
        return id != default;
    }

    /// <inheritdoc/>
    public int CompareTo(Id<TOwner> other) => string.CompareOrdinal(Value, other.Value);

    /// <inheritdoc/>
    public override string ToString() => Value;

    private static bool IsDevice(string value) => value switch
    {
        "con" or "prn" or "aux" or "nul" => true,
        { Length: 4 } when value.StartsWith("com", StringComparison.Ordinal) || value.StartsWith("lpt", StringComparison.Ordinal) => char.IsAsciiDigit(value[3]),
        _ => false,
    };
}
