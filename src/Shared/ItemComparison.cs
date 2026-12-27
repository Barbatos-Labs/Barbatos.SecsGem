// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Internal;

/// <summary>How two values stand to each other, for the conditions a request gives.</summary>
/// <remarks>
/// <para>
/// Compile-linked into the packages whose requests have conditions. The items they compare have no format of
/// their own, so what "less than" means between two of them is settled here, once: numbers as numbers whatever
/// their formats are, text by its characters, and anything else equal or not.
/// </para>
/// <para>
/// Two that have no such relation are neither a yes nor a no. An end that compared a number with a word is told
/// so, where "nothing matched" would have read as an answer.
/// </para>
/// </remarks>
internal static class ItemComparison
{
    /// <summary>Whether two values are the same, or null when they cannot be compared.</summary>
    internal static bool? AreEqual(SecsItem left, SecsItem right)
    {
        if (left.Format.IsText() && right.Format.IsText())
        {
            return string.Equals(Text(left), Text(right), StringComparison.Ordinal);
        }

        if (Numbers(left) is { } some && Numbers(right) is { } others)
        {
            return some.Count == others.Count && some.Zip(others, static (a, b) => Compare(a, b) == 0).All(static same => same);
        }

        return left.Format == right.Format ? left.ToByteArray().AsSpan().SequenceEqual(right.ToByteArray()) : null;
    }

    /// <summary>Which of two values comes first, or null when neither does.</summary>
    internal static int? Order(SecsItem left, SecsItem right)
    {
        if (left.Format.IsText() && right.Format.IsText())
        {
            return string.CompareOrdinal(Text(left), Text(right));
        }

        return Numbers(left) is [var one] && Numbers(right) is [var other] ? Compare(one, other) : null;
    }

    /// <summary>Whether a value is one of a set, or null when the other is not one.</summary>
    internal static bool? IsInSet(SecsItem value, SecsItem set)
    {
        if (set.IsList)
        {
            // An entry of another kind is not the value, and does not stop the rest from being it.
            return set.Items.ToArray().Any(entry => AreEqual(value, entry) is true);
        }

        return Numbers(set) is { } numbers && Numbers(value) is [var one] ? numbers.Any(number => Compare(one, number) == 0) : null;
    }

    /// <summary>Whether a text is somewhere in another, or null when either is not text.</summary>
    internal static bool? Contains(SecsItem whole, SecsItem part)
        => whole.Format.IsText() && part.Format.IsText() ? Text(whole).Contains(Text(part), StringComparison.Ordinal) : null;

    /// <summary>Reads one whole number that is not negative, in any format, as itself or not at all.</summary>
    internal static ulong? ReadUnsigned(SecsItem item)
        => Numbers(item) is [{ Whole: { } whole }] && whole >= 0 ? (ulong)whole : null;

    /// <summary>Compares two numbers, and whole ones exactly: two identifiers past 2^53 are not the same.</summary>
    private static int? Compare(Number left, Number right)
    {
        if (left.Whole is { } a && right.Whole is { } b)
        {
            return a.CompareTo(b);
        }

        return double.IsNaN(left.Value) || double.IsNaN(right.Value) ? null : left.Value.CompareTo(right.Value);
    }

    private static List<Number>? Numbers(SecsItem item) => item.Format switch
    {
        SecsFormat.Binary or SecsFormat.U1 => Whole(item.GetSpan<byte>()),
        SecsFormat.U2 => Whole(item.GetSpan<ushort>()),
        SecsFormat.U4 => Whole(item.GetSpan<uint>()),
        SecsFormat.U8 => Whole(item.GetSpan<ulong>()),
        SecsFormat.I1 => Whole(item.GetSpan<sbyte>()),
        SecsFormat.I2 => Whole(item.GetSpan<short>()),
        SecsFormat.I4 => Whole(item.GetSpan<int>()),
        SecsFormat.I8 => Whole(item.GetSpan<long>()),
        SecsFormat.F4 => Real(item.GetSpan<float>()),
        SecsFormat.F8 => Real(item.GetSpan<double>()),
        _ => null,
    };

    private static List<Number> Whole<T>(ReadOnlySpan<T> values)
        where T : unmanaged, System.Numerics.IBinaryInteger<T>
    {
        List<Number> numbers = new(values.Length);

        foreach (var value in values)
        {
            var whole = Int128.CreateChecked(value);
            numbers.Add(new Number(whole, (double)whole));
        }

        return numbers;
    }

    private static List<Number> Real<T>(ReadOnlySpan<T> values)
        where T : unmanaged, System.Numerics.IFloatingPoint<T>
    {
        List<Number> numbers = new(values.Length);

        foreach (var value in values)
        {
            numbers.Add(new Number(null, double.CreateChecked(value)));
        }

        return numbers;
    }

    private static string Text(SecsItem item) => item.Count == 0 ? string.Empty : item.GetString();

    private readonly record struct Number(Int128? Whole, double Value);
}
