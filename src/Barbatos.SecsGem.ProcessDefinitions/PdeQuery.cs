// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>One condition on the elements of a directory: an attribute, a comparison and a value.</summary>
public sealed class PdeCondition
{
    /// <summary>Makes a condition.</summary>
    /// <param name="attribute">The attribute - <c>PDEATTRIBUTENAME</c>.</param>
    /// <param name="comparison">How it has to stand to the value - <c>COMPARISONOPERATOR</c>.</param>
    /// <param name="value">The value - <c>PDEATTRIBUTEVALUE</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="attribute"/> cannot be in a condition, or <paramref name="comparison"/> is not one.
    /// </exception>
    public PdeCondition(PdeAttribute attribute, PdeComparison comparison, PdeValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!CanBeCompared(attribute))
        {
            throw new ArgumentOutOfRangeException(nameof(attribute), attribute, "The attribute cannot be in a condition.");
        }

        if (!Enum.IsDefined(comparison))
        {
            throw new ArgumentOutOfRangeException(nameof(comparison), comparison, "There is no such comparison.");
        }

        Attribute = attribute;
        Comparison = comparison;
        Value = value;
    }

    /// <summary>Makes a condition on a text.</summary>
    /// <param name="attribute">The attribute - <c>PDEATTRIBUTENAME</c>.</param>
    /// <param name="comparison">How it has to stand to the text - <c>COMPARISONOPERATOR</c>.</param>
    /// <param name="text">The text - <c>PDEATTRIBUTEVALUE</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="attribute"/> cannot be in a condition, or <paramref name="comparison"/> is not one.
    /// </exception>
    public PdeCondition(PdeAttribute attribute, PdeComparison comparison, string text)
        : this(attribute, comparison, PdeValue.From(text))
    {
    }

    /// <summary>Gets the attribute.</summary>
    public PdeAttribute Attribute { get; }

    /// <summary>Gets how it has to stand to the value.</summary>
    public PdeComparison Comparison { get; }

    /// <summary>Gets the value.</summary>
    public PdeValue Value { get; }

    /// <summary>Whether an attribute can be in a condition: two of them have no code in the list for it.</summary>
    internal static bool CanBeCompared(PdeAttribute attribute)
        => Enum.IsDefined(attribute) && attribute is not (PdeAttribute.MaxAntecedents or PdeAttribute.Checksum);

    /// <summary>Whether what an element has meets this, or null when the two cannot be compared that way.</summary>
    internal bool? IsMetBy(PdeValue current)
    {
        using var left = current.CreateItem();
        using var right = Value.CreateItem();

        return Comparison switch
        {
            PdeComparison.EqualTo => ItemComparison.AreEqual(left, right),
            PdeComparison.NotEqualTo => !ItemComparison.AreEqual(left, right),
            PdeComparison.Contains => ItemComparison.Contains(left, right),
            PdeComparison.DoesNotContain => !ItemComparison.Contains(left, right),
            PdeComparison.LessThan => ItemComparison.Order(left, right) is { } order ? order < 0 : null,
            PdeComparison.LessThanOrEqualTo => ItemComparison.Order(left, right) is { } order ? order <= 0 : null,
            PdeComparison.GreaterThan => ItemComparison.Order(left, right) is { } order ? order > 0 : null,
            _ => ItemComparison.Order(left, right) is { } order ? order >= 0 : null,
        };
    }
}

/// <summary>A question for a directory: which elements, and what about them - S19F1.</summary>
public sealed class PdeQuery
{
    /// <summary>What the elements have to meet, all of it. With none, every element is meant.</summary>
    public IReadOnlyList<PdeCondition> Conditions { get; init; } = [];

    /// <summary>What to say about each beside its identifier - <c>PDEATTRIBUTE</c>. With none, nothing.</summary>
    public IReadOnlyList<PdeAttribute> Attributes { get; init; } = [];

    /// <summary>Answers this question from a list of elements.</summary>
    /// <param name="elements">Every element there is, each with every attribute it has.</param>
    /// <returns>
    /// The elements that meet the conditions, with the attributes that were asked for, or
    /// <see cref="PdeListStatus.BadFilter"/> when a condition compares two things that cannot be compared.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="elements"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Text is compared by its characters, so a date has to be written with the year first for "less than" to
    /// mean "earlier". An element that does not have an attribute meets no condition on it, not even that it is
    /// different; one that is asked for and is not there is left out of the answer. No source says any of this.
    /// </remarks>
    public PdeListing Answer(IEnumerable<PdeDescription> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);

        List<PdeDescription> found = [];

        foreach (var element in elements)
        {
            var isMet = true;

            foreach (var condition in Conditions)
            {
                // Every condition is looked at, met or not: a wrong one is wrong whatever the others say.
                switch (element.Find(condition.Attribute) is { } value ? condition.IsMetBy(value) : false)
                {
                    case null:
                        return PdeListing.Refused(PdeListStatus.BadFilter, $"{condition.Attribute} cannot be compared with that value.");

                    case false:
                        isMet = false;
                        break;
                }
            }

            if (isMet)
            {
                found.Add(new PdeDescription(
                    element.Uid,
                    [.. Attributes.SelectMany(attribute => element.Attributes.Where(one => one.Attribute == attribute).Take(1))]));
            }
        }

        return new PdeListing { Elements = found };
    }
}

/// <summary>One attribute of an element, and what it says.</summary>
/// <param name="Attribute">Which - <c>PDEATTRIBUTE</c>. A code with no name here is as it came.</param>
/// <param name="Value">What it says - <c>PDEATTRIBUTEVALUE</c>.</param>
public sealed record PdeAttributeValue(PdeAttribute Attribute, PdeValue Value)
{
    /// <summary>Initialises an attribute whose value is text.</summary>
    /// <param name="attribute">Which.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public PdeAttributeValue(PdeAttribute attribute, string text)
        : this(attribute, PdeValue.From(text))
    {
    }
}

/// <summary>What a directory says about one element.</summary>
/// <param name="Uid">Which - <c>UID</c>.</param>
/// <param name="Attributes">What was said about it.</param>
public sealed record PdeDescription(string Uid, IReadOnlyList<PdeAttributeValue> Attributes)
{
    /// <summary>Finds what an attribute says.</summary>
    /// <param name="attribute">Which.</param>
    /// <returns>The value, or <see langword="null"/> when nothing was said about it.</returns>
    public PdeValue? Find(PdeAttribute attribute)
        => Attributes.FirstOrDefault(one => one.Attribute == attribute)?.Value;
}

/// <summary>A directory, or why there is none - S19F2.</summary>
public sealed class PdeListing
{
    /// <summary>How it went - <c>DIRRSPSTAT</c>.</summary>
    public PdeListStatus Status { get; init; }

    /// <summary>More about that - <c>STATUSTXT</c>.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>The elements that meet the conditions.</summary>
    public IReadOnlyList<PdeDescription> Elements { get; init; } = [];

    /// <summary>Gets a value indicating whether the directory is here.</summary>
    public bool IsSuccessful => Status is PdeListStatus.Listed;

    /// <summary>Says that there is no directory.</summary>
    /// <param name="status">Why.</param>
    /// <param name="text">More about that.</param>
    /// <returns>The answer.</returns>
    public static PdeListing Refused(PdeListStatus status, string text = "") => new() { Status = status, Text = text };
}
