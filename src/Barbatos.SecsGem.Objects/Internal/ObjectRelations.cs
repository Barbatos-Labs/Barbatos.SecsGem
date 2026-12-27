// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.Objects;

/// <summary>How two values stand to each other, for the conditions of S14F1.</summary>
/// <remarks><see cref="ItemComparison"/> says what the relations mean between two values.</remarks>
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
            return ItemComparison.IsInSet(value, attribute) is { } isIn ? isIn == (relation is ObjectAttributeRelation.ValueIsInSet) : null;
        }

        if (relation is ObjectAttributeRelation.ValueEquals or ObjectAttributeRelation.ValueDiffers)
        {
            return ItemComparison.AreEqual(value, attribute) is { } same ? same == (relation is ObjectAttributeRelation.ValueEquals) : null;
        }

        return ItemComparison.Order(value, attribute) is { } order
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
}
