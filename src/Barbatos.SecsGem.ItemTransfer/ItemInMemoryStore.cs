// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>An item store that is gone when the process is.</summary>
/// <remarks>For a simulator, a test, or an end whose items come from somewhere else each time it starts.</remarks>
public sealed class ItemInMemoryStore : IItemStore
{
#if NET9_0_OR_GREATER
    private readonly System.Threading.Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    private readonly SortedDictionary<ItemKey, Item> _items = [];
    private readonly ItemStoreRules _rules;

    /// <summary>Initialises a store with no items.</summary>
    /// <param name="types">The types it has a place for.</param>
    /// <exception cref="ArgumentNullException"><paramref name="types"/> or one of them is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two of them have one name.</exception>
    public ItemInMemoryStore(params IEnumerable<ItemType> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        _rules = new ItemStoreRules(types);
    }

    /// <summary>Gets how many items it takes, of all types together. 1000 unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumItems
    {
        get => _rules.MaximumItems;
        init => _rules.MaximumItems = value;
    }

    /// <summary>Gets how many bytes an item may have. 128 MiB unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumLength
    {
        get => _rules.MaximumLength;
        init => _rules.MaximumLength = value;
    }

    /// <summary>Gets how many items there are, of all types together.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _items.Count;
            }
        }
    }

    /// <summary>Puts an item in the store, from this end's own application.</summary>
    /// <param name="item">The item. One with the same type and identifier is replaced.</param>
    /// <returns>The answer. An item of a read-only type is taken here, and only here.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public ItemReply Put(Item item) => Keep(item, isOwn: true);

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(_rules.Types);

    /// <inheritdoc/>
    public ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken)
    {
        if (_rules.RefuseType(type, isWriting: false) is { } refusal)
        {
            return ValueTask.FromResult(new ItemListing { Acknowledgement = refusal.Acknowledgement, Error = refusal.Error });
        }

        lock (_lock)
        {
            return ValueTask.FromResult(new ItemListing
            {
                Items = [.. _items.Values.Where(item => item.Type == type).Select(static item => item.Description)],
            });
        }
    }

    /// <inheritdoc/>
    public ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (_lock)
        {
            return ValueTask.FromResult(_rules.Refuse(item, Others(item)) ?? ItemReply.Accepted);
        }
    }

    /// <inheritdoc/>
    public ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken)
        => ValueTask.FromResult(Keep(item, isOwn: false));

    /// <inheritdoc/>
    public ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var refusal = _rules.RefuseType(type, isWriting: false);

            if (refusal is null && _items.TryGetValue(new ItemKey(type, id), out var item))
            {
                return ValueTask.FromResult(ItemData.Found(item));
            }

            refusal ??= ItemStoreRules.Unknown(type, id);

            return ValueTask.FromResult(ItemData.Refused(refusal.Acknowledgement, refusal.Error));
        }
    }

    /// <inheritdoc/>
    public ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken)
    {
        if (_rules.RefuseType(type, isWriting: true) is { } refusal)
        {
            return ValueTask.FromResult(new ItemDeletion { Acknowledgement = refusal.Acknowledgement });
        }

        lock (_lock)
        {
            ids ??= [.. _items.Keys.Where(key => key.Type == type).Select(static key => key.Id)];

            return ValueTask.FromResult(ItemDeletion.From(
                [.. ids.Distinct().Where(id => !_items.Remove(new ItemKey(type, id))).Select(id => ItemStoreRules.NotDeleted(id, ItemStoreRules.Unknown(type, id)))]));
        }
    }

    private ItemReply Keep(Item item, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(item);

        var description = item.Description;

        lock (_lock)
        {
            if (_rules.Refuse(description, Others(description), isOwn) is { } refusal)
            {
                return refusal;
            }

            _items[ItemKey.Of(description)] = item;

            return ItemReply.Accepted;
        }
    }

    private int Others(ItemDescription item) => _items.Count - (_items.ContainsKey(ItemKey.Of(item)) ? 1 : 0);
}
