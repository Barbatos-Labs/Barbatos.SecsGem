// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>What the two stores of this package refuse, which is the same.</summary>
internal sealed class ItemStoreRules
{
    internal const int DefaultMaximumItems = 1_000;
    internal const int DefaultMaximumLength = 128 * 1024 * 1024;

    private readonly Dictionary<string, ItemType> _types = new(StringComparer.Ordinal);

    internal ItemStoreRules(IEnumerable<ItemType> types)
    {
        List<ItemType> order = [];

        foreach (var type in types)
        {
            ArgumentNullException.ThrowIfNull(type, nameof(types));

            if (!_types.TryAdd(type.Name, type))
            {
                throw new ArgumentException($"The type '{type.Name}' is there twice.", nameof(types));
            }

            order.Add(type);
        }

        Types = order;
    }

    internal IReadOnlyList<ItemType> Types { get; }

    internal int MaximumItems { get; set => field = Positive(value); } = DefaultMaximumItems;

    internal int MaximumLength { get; set => field = Positive(value); } = DefaultMaximumLength;

    /// <summary>Why nothing can be done with a type, or null when it can.</summary>
    internal ItemReply? RefuseType(string type, bool isWriting)
        => !_types.TryGetValue(type, out var known)
            ? ItemReply.Refused(ItemAcknowledgement.InvalidType, $"There is no item type '{type}' here.")
            : isWriting && known.IsReadOnly
                ? ItemReply.Refused(ItemAcknowledgement.PermissionDenied, $"Items of type '{type}' can only be read.")
                : null;

    /// <summary>Why an item is not taken, or null when it is.</summary>
    /// <param name="item">The item.</param>
    /// <param name="others">How many items there are besides one of the same name.</param>
    /// <param name="isOwn">Whether it is this end's own application that puts it there.</param>
    internal ItemReply? Refuse(ItemDescription item, int others, bool isOwn = false)
        => RefuseType(item.Type, isWriting: !isOwn)
            ?? (item.Length > (ulong)MaximumLength
                ? ItemReply.Refused(ItemAcknowledgement.TooLarge, $"An item here has at most {MaximumLength} bytes.")
                : others >= MaximumItems
                    ? ItemReply.Refused(ItemAcknowledgement.TooManyItems, $"There are {MaximumItems} items here already.")
                    : null);

    internal static ItemReply Unknown(string type, string id)
        => ItemReply.Refused(ItemAcknowledgement.UnknownItem, $"There is no item '{id}' of type '{type}' here.");

    internal static ItemFailure NotDeleted(string id, ItemReply why)
        => new() { Id = id, Acknowledgement = why.Acknowledgement, Error = why.Error };

    private static int Positive(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);

        return value;
    }
}
