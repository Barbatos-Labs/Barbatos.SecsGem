// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>An item store that outlives the process, with each item in a file of its own.</summary>
/// <remarks>
/// <para>
/// An item is on the disk before the other end is told that it was taken. It is written under a temporary
/// name and renamed, so a file is a whole item or there is none. The name of the file is a number: the
/// identifier came from the other end and is kept inside, so it can never become part of a path.
/// </para>
/// <para>
/// <strong>Only what an item is stays in memory.</strong> What is in it is read from the disk each time
/// somebody asks, because a listing of forty items should not cost forty files of memory.
/// </para>
/// <para>
/// An item that was arriving in parts when the process ended is not here. It was never whole, and its sender
/// was never told otherwise.
/// </para>
/// <para>One store to a directory. Two would give two items one number.</para>
/// </remarks>
public sealed class ItemFileStore : IItemStore, IDisposable
{
    /// <summary>The extension a finished item has.</summary>
    public const string RecordExtension = ".item";

    /// <summary>The first field of a record, which says how to read the rest.</summary>
    /// <remarks>The records of before had no such field and were about something else. They are left alone.</remarks>
    private const string Layout = "item-2";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SortedDictionary<ItemKey, Held> _items = [];
    private readonly ItemStoreRules _rules;
    private readonly DurableRecordDirectory _records;
    private readonly ILogger _logger;
    private long _next;

    /// <summary>Opens a store over a directory and takes up what is in it.</summary>
    /// <param name="directory">Where the items are. It is created when it is not there.</param>
    /// <param name="types">The types the store has a place for.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/>, <paramref name="types"/> or one of the types is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two of the types have one name.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    /// <remarks>
    /// A file this version cannot read is left where it is. So is an item whose type is not among
    /// <paramref name="types"/>: nobody can ask for it, and it is there again when the type is.
    /// </remarks>
    public ItemFileStore(string directory, IEnumerable<ItemType> types, ILogger<ItemFileStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(types);

        _logger = logger ?? NullLogger<ItemFileStore>.Instance;
        _rules = new ItemStoreRules(types);
        _records = new DurableRecordDirectory(directory, RecordExtension, _logger);

        foreach (var (sequence, path) in _records.Records())
        {
            _next = sequence + 1;

            if (Read(sequence, path) is not { } held)
            {
                _logger.LogWarning("The file {Path} is not an item this version can read. It was left alone.", path);
                continue;
            }

            var key = ItemKey.Of(held.What);

            if (_items.TryGetValue(key, out var older))
            {
                _logger.LogWarning("Two files are item {Item}. The older, number {Number}, is deleted.", key, older.Sequence);
                _records.Delete(older.Sequence);
            }

            _items[key] = held;
        }
    }

    /// <summary>Gets how many items it takes, of all types together. 1000 unless it is set.</summary>
    /// <remarks>A directory that already has more keeps them all, and takes no new one.</remarks>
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

    /// <summary>Gets the directory, as a full path.</summary>
    public string Directory => _records.Path;

    /// <summary>Puts an item in the store, from this end's own application.</summary>
    /// <param name="item">The item. One with the same type and identifier is replaced.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. An item of a read-only type is taken here, and only here.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The item could not be written. The store is as it was.</exception>
    public ValueTask<ItemReply> PutAsync(Item item, CancellationToken cancellationToken = default)
        => KeepAsync(item, isOwn: true, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(_rules.Types);

    /// <inheritdoc/>
    public async ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken)
    {
        if (_rules.RefuseType(type, isWriting: false) is { } refusal)
        {
            return new ItemListing { Acknowledgement = refusal.Acknowledgement, Error = refusal.Error };
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return new ItemListing { Items = [.. _items.Values.Select(static held => held.What).Where(item => item.Type == type)] };
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return _rules.Refuse(item, Others(item)) ?? ItemReply.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The item could not be written. The store is as it was.</exception>
    public ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken)
        => KeepAsync(item, isOwn: false, cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="IOException">The item is here and could not be read.</exception>
    public async ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken)
    {
        if (_rules.RefuseType(type, isWriting: false) is { } refusal)
        {
            return ItemData.Refused(refusal.Acknowledgement, refusal.Error);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_items.TryGetValue(new ItemKey(type, id), out var held))
            {
                var unknown = ItemStoreRules.Unknown(type, id);

                return ItemData.Refused(unknown.Acknowledgement, unknown.Error);
            }

            var chunks = await _records.ReadTailAsync(
                held.Sequence,
                held.Offset,
                (int)held.What.Length,
                ItemContent.ChunkSize,
                cancellationToken).ConfigureAwait(false);

            return ItemData.Found(new Item
            {
                Type = held.What.Type,
                Id = held.What.Id,
                Version = held.What.Version,
                Content = new ItemContent(new ChunkedBytes(chunks)),
            });
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken)
    {
        if (_rules.RefuseType(type, isWriting: true) is { } refusal)
        {
            return new ItemDeletion { Acknowledgement = refusal.Acknowledgement };
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            ids ??= [.. _items.Keys.Where(key => key.Type == type).Select(static key => key.Id)];

            return ItemDeletion.From(
                [.. ids.Distinct().Select(id => (Id: id, Why: Delete(new ItemKey(type, id)))).Where(one => one.Why is not null).Select(one => ItemStoreRules.NotDeleted(one.Id, one.Why!))]);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Releases the store. What is on the disk stays there.</summary>
    public void Dispose() => _gate.Dispose();

    private ItemReply? Delete(ItemKey key)
    {
        if (!_items.TryGetValue(key, out var held))
        {
            return ItemStoreRules.Unknown(key.Type, key.Id);
        }

        _records.Delete(held.Sequence);

        // An item said to be gone and still on the disk would be back after a restart.
        if (File.Exists(_records.PathFor(held.Sequence)))
        {
            _logger.LogError("Item {Item} could not be deleted from the disk, and is still here.", key);

            return ItemReply.Refused(ItemAcknowledgement.Unspecified, "The item could not be deleted from the disk.");
        }

        _items.Remove(key);

        return null;
    }

    private async ValueTask<ItemReply> KeepAsync(Item item, bool isOwn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        var what = item.Description;
        var key = ItemKey.Of(what);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_rules.Refuse(what, Others(what), isOwn) is { } refusal)
            {
                return refusal;
            }

            // An item that is replaced keeps its number, so the rename that puts the new one there is what
            // takes the old one away.
            var sequence = _items.TryGetValue(key, out var held) ? held.Sequence : _next;

            ReadOnlyMemory<byte>[] fields =
            [
                DurableRecordDirectory.Bytes(Layout),
                DurableRecordDirectory.Bytes(what.Type),
                DurableRecordDirectory.Bytes(what.Id),
                DurableRecordDirectory.Bytes(what.Version),
            ];

            await _records.WriteRecordAsync(sequence, fields, item.Content.Chunks, cancellationToken).ConfigureAwait(false);

            _next = Math.Max(_next, sequence + 1);
            _items[key] = Read(sequence, _records.PathFor(sequence))
                ?? throw new IOException($"Item {key} was written and could not be read back.");

            return ItemReply.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    private int Others(ItemDescription item) => _items.Count - (_items.ContainsKey(ItemKey.Of(item)) ? 1 : 0);

    private Held? Read(long sequence, string path)
        => _records.TryReadFields(path) is ({ Count: 4 } fields, { } length, var offset)
            && DurableRecordDirectory.Text(fields[0]) == Layout
                ? new Held(
                    sequence,
                    new ItemDescription
                    {
                        Type = DurableRecordDirectory.Text(fields[1]),
                        Id = DurableRecordDirectory.Text(fields[2]),
                        Version = DurableRecordDirectory.Text(fields[3]),
                        Length = (ulong)length,
                    },
                    offset)
                : null;

    private sealed record Held(long Sequence, ItemDescription What, long Offset);
}
