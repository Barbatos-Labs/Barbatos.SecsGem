// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>What names an item: its type and its identifier, compared letter for letter.</summary>
internal readonly record struct ItemKey(string Type, string Id) : IComparable<ItemKey>
{
    internal static ItemKey Of(ItemDescription item) => new(item.Type, item.Id);

    public int CompareTo(ItemKey other)
    {
        var byType = string.CompareOrdinal(Type, other.Type);

        return byType != 0 ? byType : string.CompareOrdinal(Id, other.Id);
    }

    public override string ToString() => $"'{Id}' of type '{Type}'";
}
