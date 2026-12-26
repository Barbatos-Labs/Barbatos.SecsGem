// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>How two values stand to each other, for the conditions of S14F1.</summary>
/// <remarks>
/// <para>
/// <c>ATTRDATA</c> has no format of its own, so what "less than" means between two of them is settled
/// here: numbers as numbers whatever their formats are, text by its characters, and anything else equal
/// or not.
/// </para>
/// <para>
/// Two that have no such relation are neither a yes nor a no. A host that compared a capacity with a word
/// is told so, where "no object matched" would have read as an answer.
/// </para>
/// </remarks>
internal static class ObjectRelations
{
    /// <summary>Whether a value stands in a relation to an attribute.</summary>
    /// <param name="value">What the request gave.</param>
    /// <param name="relation">The relation, said of <paramref name="value"/>.</param>
    /// <param name="attribute">What the object has.</param>
    /// <returns><see langword="null"/> when the two cannot be compared that way.</returns>
    internal static bool? Matches(SecsItem value, ObjectAttributeRelation relation, SecsItem attribute)
    {
        if (relation is ObjectAttributeRelation.ValueIsInSet or ObjectAttributeRelation.ValueIsNotInSet)
        {
            return IsInSet(value, attribute) is { } isIn ? isIn == (relation is ObjectAttributeRelation.ValueIsInSet) : null;
        }

        if (relation is ObjectAttributeRelation.ValueEquals or ObjectAttributeRelation.ValueDiffers)
        {
            return AreEqual(value, attribute) is { } same ? same == (relation is ObjectAttributeRelation.ValueEquals) : null;
        }

        return Order(value, attribute) is { } order
            ? relation switch
            {
                ObjectAttributeRelation.ValueIsLess => order < 0,
                ObjectAttributeRelation.ValueIsLessOrEqual => order <= 0,
                ObjectAttributeRelation.ValueIsGreater => order > 0,
                ObjectAttributeRelation.ValueIsGreaterOrEqual => order >= 0,
                _ => null,
            }
            : null;
    }

    private static bool? IsInSet(SecsItem value, SecsItem set)
    {
        if (set.IsList)
        {
            // An entry of another kind is not the value, and does not stop the rest from being it.
            return set.Items.ToArray().Any(entry => AreEqual(value, entry) is true);
        }

        return Numbers(set) is { } numbers && Numbers(value) is [var one] ? numbers.Any(number => Compare(one, number) == 0) : null;
    }

    private static bool? AreEqual(SecsItem left, SecsItem right)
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

    private static int? Order(SecsItem left, SecsItem right)
    {
        if (left.Format.IsText() && right.Format.IsText())
        {
            return string.CompareOrdinal(Text(left), Text(right));
        }

        return Numbers(left) is [var one] && Numbers(right) is [var other] ? Compare(one, other) : null;
    }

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
