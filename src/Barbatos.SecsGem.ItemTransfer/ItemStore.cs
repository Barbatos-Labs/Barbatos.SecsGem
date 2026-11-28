// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>
/// The items this end has, and what the other end may do to them.
/// </summary>
/// <remarks>
/// <para>
/// Six methods, one per primary this end answers: list what there is, hand back an item's
/// attributes, decide whether an item may be sent, take one, abort a transfer and delete an item.
/// </para>
/// <para>
/// <strong>Both ends of stream 21 have one of these</strong>, which is the thing that makes this
/// package unlike the rest: every row of the stream travels either way, so a peer is not a host or
/// an equipment but something with items that can ask and be asked. A process that only ever sends
/// still needs a store, because the other end may ask it for a directory.
/// </para>
/// <para>
/// <strong>Half can refuse and half cannot.</strong> S21F6 carries a <c>GRANT</c>, and S21F8,
/// S21F16 and S21F18 carry an acknowledgement, so the transfer request, the data send, the abort
/// and the delete all have somewhere to put a no. S21F2 and S21F4 carry no code at all - a
/// directory and an attribute list are data and nothing else - so an unknown item comes back as an
/// empty list.
/// </para>
/// <para>
/// Every method is awaited inside the transaction the other end is waiting on, so none should be
/// slow.
/// </para>
/// </remarks>
public interface IItemStore
{
    /// <summary>Lists the items this end has - S21F1.</summary>
    /// <param name="itemType">Which kind - <c>ITEMTYPE</c>. Empty asks for every kind.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Them. Empty is a legitimate answer.</returns>
    /// <remarks>
    /// The reference gives <c>ITEMTYPE</c> no vocabulary, so what a type means is the two ends'
    /// own business and nothing here interprets it.
    /// </remarks>
    ValueTask<IReadOnlyList<Item>> ListAsync(string itemType, CancellationToken cancellationToken);

    /// <summary>Hands back an item's attributes - S21F3.</summary>
    /// <param name="request">Which item, and which attributes. An empty attribute list asks for all of them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Them, or an empty list when there is no such item.</returns>
    /// <remarks>
    /// <para>
    /// The values are <c>ATTRDATA</c>, an <c>L</c> in the dictionary and E39's own item - so an
    /// attribute here is the same pair <c>Barbatos.SecsGem.Objects</c> serves on stream 14. An
    /// empty list is the only refusal S21F4 has, because it carries no acknowledgement code.
    /// </para>
    /// <para>
    /// <strong>Whatever a store hands back stays the store's.</strong> This library copies each
    /// value into the reply it builds and disposes neither, so a store may hand back the item it is
    /// holding and a store that holds bytes may hand back a fresh one - the two shipped here do one
    /// each, and the other end cannot tell. What a store must not do is hand back an item it has
    /// already given to a message, since the first of the two disposed takes the other's payload
    /// with it.
    /// </para>
    /// </remarks>
    ValueTask<IReadOnlyList<ItemAttribute>> AttributesAsync(
        ItemAttributeRequest request,
        CancellationToken cancellationToken);

    /// <summary>Decides whether an item may be sent to this end - S21F5.</summary>
    /// <param name="request">Which item, whose correlation number, and how large the sender says it is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant.</returns>
    /// <remarks>The cheap place to say no: after the grant, the next message is the whole item.</remarks>
    ValueTask<ItemTransferGrant> RequestAsync(
        ItemTransferRequest request,
        CancellationToken cancellationToken);

    /// <summary>Takes an item the other end sent - S21F7.</summary>
    /// <param name="itemId">Which item - <c>ITEMID</c>.</param>
    /// <param name="dataId">The sender's correlation number - <c>DATAID</c>.</param>
    /// <param name="data">The contents, already copied out of the arriving message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was accepted.</returns>
    ValueTask<ItemAcknowledgement> SaveAsync(
        string itemId,
        uint dataId,
        ItemPayload data,
        CancellationToken cancellationToken);

    /// <summary>Decides whether an item may be sent in blocks - S21F9, answered by S21F10.</summary>
    /// <param name="request">Which item, whose correlation number, and how large a block the sender means to use.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant, and the block size this end will take.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Defaulted: refuses</strong>, so a store written against the unblocked half still
    /// compiles and still answers - with <c>GRANT</c> 2, no space available, which is the nearest
    /// of the four codes the table names to "I do not do this".
    /// </para>
    /// <para>
    /// A store may answer with a <strong>smaller</strong> block size than it was offered and that
    /// is an acceptance, not a refusal: it is the one thing this row adds over S21F5, and the
    /// reason S21F10 carries a second item at all.
    /// </para>
    /// </remarks>
    ValueTask<ItemBlockGrant> RequestBlocksAsync(
        ItemBlockRequest request,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(new ItemBlockGrant
        {
            Grant = ItemTransferGrant.NoSpace,
            BlockSize = 0,
        });

    /// <summary>Takes one block of an item - S21F11, answered by S21F12.</summary>
    /// <param name="itemId">Which item - <c>ITEMID</c>.</param>
    /// <param name="blockNumber">Which block - <c>BLKNUM</c>.</param>
    /// <param name="last">Whether this is the last one - <c>BLKEND</c>.</param>
    /// <param name="data">The block, already copied out of the arriving message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the block was taken.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Defaulted: refuses.</strong> <c>BLKACK</c> has no table, so a refusal says only
    /// that - zero is accepted, read off the 41 of the reference's 42 tabled <c>*ACK</c> items
    /// that say so and corroborated by this family's own defined <c>ITEMACK</c>.
    /// </para>
    /// <para>
    /// <strong>Blocks must arrive in order and nothing in the reference says so</strong>, which
    /// makes it this store's rule rather than E5's - and a forced one: no row carries a block's
    /// offset, and <c>BLKSIZE</c> is negotiated once for the whole transfer, so a receiver that
    /// took block seven before block six would have nowhere to put it. The first block's number
    /// sets the base, because nothing says whether counting starts at nought or one, and each
    /// later one must be the previous plus one.
    /// </para>
    /// <para>
    /// The item appears in the directory only when the last block has arrived. A transfer
    /// interrupted half way is a transaction in flight, so nothing is written for it and a restart
    /// ends it - the rule every grant here keeps.
    /// </para>
    /// </remarks>
    ValueTask<ItemAcknowledgement> SaveBlockAsync(
        string itemId,
        uint blockNumber,
        bool last,
        ItemPayload data,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(ItemAcknowledgement.Denied);

    /// <summary>Aborts a transfer - S21F15.</summary>
    /// <param name="itemId">Which item's transfer.</param>
    /// <param name="dataId">Which transfer of it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was aborted.</returns>
    /// <remarks>Aborting is not deleting - S21F17 is the message that deletes, and it is the only one in the stream that does.</remarks>
    ValueTask<ItemAcknowledgement> AbortAsync(
        string itemId,
        uint dataId,
        CancellationToken cancellationToken);

    /// <summary>Deletes an item - S21F17.</summary>
    /// <param name="itemId">Which item.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was deleted.</returns>
    /// <remarks>
    /// The one destructive message this package implements, and the only one stream 21 has. Streams
    /// 8 and 13 have none at all, which is why neither of those packages can remove anything.
    /// </remarks>
    ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken cancellationToken);
}

/// <summary>
/// An item store that keeps everything in memory.
/// </summary>
/// <remarks>
/// <para>
/// Enough for a simulator, a test, or a peer that passes items straight on. Anything that must
/// survive a restart writes its own store; there is no snapshot pair here, for the reason the other
/// transfer packages give - an item is not state a machine claims about itself.
/// </para>
/// <para>
/// <strong>It enforces the request-before-send sequence</strong>, which is this class's choice and
/// not E5's: an item must be granted before <see cref="SaveAsync"/> will take it. The
/// acknowledgement has one refusal and no way to say which of several things went wrong, because
/// none of stream 21's acknowledgement items has a table at all.
/// </para>
/// </remarks>
public sealed class ItemInMemoryStore : IItemStore
{
    private readonly ConcurrentDictionary<string, Held> _items = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, uint> _granted = new(StringComparer.Ordinal);

    // A blocked transfer half way through: the correlation number it was granted for, the block
    // size this end agreed to, the number of the block that arrived last, and the bytes so far.
    // A transaction in flight like the grant above, so nothing here is durable and a restart ends
    // it - the rule every store in this repository keeps about what was in progress.
    private readonly ConcurrentDictionary<string, Blocks> _blocked = new(StringComparer.Ordinal);

    /// <summary>Gets or sets how many items may be held. Default 64.</summary>
    /// <remarks>A request beyond this is refused with <see cref="ItemTransferGrant.NoSpace"/>, which is what the code is for.</remarks>
    public int Capacity { get; set; } = 64;

    /// <summary>Gets how many items are held.</summary>
    public int Count => _items.Count;

    /// <summary>Gets how many transfers have been granted and not yet sent.</summary>
    public int GrantedCount => _granted.Count;

    /// <summary>Puts an item in without a transaction, for a simulator or a test.</summary>
    /// <param name="item">What it is.</param>
    /// <param name="data">Its contents, or null for an item that is only listed.</param>
    /// <param name="attributes">Its attributes. <strong>Kept, not copied</strong> - see the remarks.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>An attribute's value stays this caller's item and is kept by reference</strong>, so
    /// do not dispose one while the store holds it. That is the whole of the obligation now:
    /// <c>ItemTransferCodec.AttributeBody</c> copies each value into the reply it builds, so an
    /// S21F3 no longer reaches into what this store is holding. It used to, and the hazard was
    /// written down here and called the caller's - which it never was, because the reply that
    /// disposed the value belonged to the library. An attribute past
    /// <c>SecsCodecOptions.PooledPayloadThreshold</c> went back to the pool after the first request
    /// and was lent out again before the second; a small one owns nothing to release, and every
    /// test of the pair set text, so nothing could fail.
    /// <see cref="ItemFileStore.AddAsync"/> copies what it is given, because a record is bytes, so
    /// a caller that wants no lifetime to think about at all can use that store.
    /// </para>
    /// <para>
    /// How a peer offers an item the other end can go and fetch, which stream 21 has no message
    /// for: there is no "I have a new item" primary, so the other end finds out with S21F1. It is
    /// also the only way an item gets attributes at all - S21F3 asks for them and no row sets one.
    /// </para>
    /// </remarks>
    public void Add(Item item, ItemPayload? data = null, IReadOnlyList<ItemAttribute>? attributes = null)
    {
        ArgumentNullException.ThrowIfNull(item);

        _items[item.Id] = new Held(item, data, attributes ?? []);
    }

    /// <summary>Gets an item, or <see langword="null"/> when there is none.</summary>
    /// <param name="itemId">Which item.</param>
    /// <returns>It.</returns>
    public Item? Find(string itemId)
        => _items.TryGetValue(itemId, out var held) ? held.What : null;

    /// <summary>Gets an item's contents, or <see langword="null"/> when there are none.</summary>
    /// <param name="itemId">Which item.</param>
    /// <returns>Them.</returns>
    public ItemPayload? Contents(string itemId)
        => _items.TryGetValue(itemId, out var held) ? held.Data : null;

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<Item>> ListAsync(string itemType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        cancellationToken.ThrowIfCancellationRequested();

        // Ordered by identifier so the other end can diff two directories, and filtered by type
        // only when one was asked for - an empty ITEMTYPE is every kind.
        IReadOnlyList<Item> listed =
        [
            .. _items.Values
                .Select(held => held.What)
                .Where(item => itemType.Length == 0 || string.Equals(item.Type, itemType, StringComparison.Ordinal))
                .OrderBy(item => item.Id, StringComparer.Ordinal),
        ];

        return ValueTask.FromResult(listed);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<ItemAttribute>> AttributesAsync(
        ItemAttributeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_items.TryGetValue(request.ItemId, out var held))
        {
            return ValueTask.FromResult<IReadOnlyList<ItemAttribute>>([]);
        }

        // An empty request asks for all of them, which is the reading stream 14 uses for the same
        // item in S14F1 rather than one this package chose.
        IReadOnlyList<ItemAttribute> answered = request.Attributes.Count == 0
            ? held.Attributes
            : [.. held.Attributes.Where(attribute =>
                request.Attributes.Contains(attribute.Name, StringComparer.Ordinal))];

        return ValueTask.FromResult(answered);
    }

    /// <inheritdoc />
    public ValueTask<ItemTransferGrant> RequestAsync(
        ItemTransferRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_items.ContainsKey(request.ItemId) && _items.Count >= Capacity)
        {
            return ValueTask.FromResult(ItemTransferGrant.NoSpace);
        }

        _granted[request.ItemId] = request.DataId;

        return ValueTask.FromResult(ItemTransferGrant.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<ItemAcknowledgement> SaveAsync(
        string itemId,
        uint dataId,
        ItemPayload data,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(data);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_granted.TryGetValue(itemId, out var granted) || granted != dataId)
        {
            // Nothing was granted for this item and this transfer, so nothing was offered. The
            // acknowledgement cannot say which of those two it was - none of stream 21's
            // acknowledgement items has a table of values.
            return ValueTask.FromResult(ItemAcknowledgement.Denied);
        }

        _granted.TryRemove(itemId, out _);

        var length = (uint)(data.Decode() is { } decoded ? Measure(decoded) : 0);

        _items[itemId] = _items.TryGetValue(itemId, out var held)
            ? held with
            {
                Data = data,
                What = new Item { Id = itemId, Type = held.What.Type, Length = length },
            }
            : new Held(new Item { Id = itemId, Length = length }, data, []);

        return ValueTask.FromResult(ItemAcknowledgement.Accepted);
    }

    /// <summary>Gets or sets the largest block this store will take, in values.</summary>
    /// <remarks>
    /// Answered back at S21F10 when a sender offers more, which is what that row's second item is
    /// for - a receiver reduces the size instead of refusing the transfer. Default 64 KiB.
    /// </remarks>
    public uint MaximumBlockSize { get; set; } = 64 * 1024;

    /// <summary>Gets how many blocked transfers are part way through.</summary>
    /// <remarks>
    /// Observable for the reason <c>GrantedCount</c> is in the recipe store: a half-received
    /// transfer is state this store keeps between two transactions, and <c>BLKACK</c> carries no
    /// table, so a test that could only read the wire could not tell a block that was taken from
    /// one that was refused.
    /// </remarks>
    public int BlockedCount => _blocked.Count;

    /// <inheritdoc />
    public ValueTask<ItemBlockGrant> RequestBlocksAsync(
        ItemBlockRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.BlockSize == 0)
        {
            // A transfer in blocks of nothing never ends, and the table has no code for "your
            // request does not make sense" - DuplicateOrInvalid is the nearest it names.
            return ValueTask.FromResult(Refuse(ItemTransferGrant.DuplicateOrInvalid));
        }

        if (!_items.ContainsKey(request.ItemId) && _items.Count >= Capacity)
        {
            return ValueTask.FromResult(Refuse(ItemTransferGrant.NoSpace));
        }

        if (_blocked.ContainsKey(request.ItemId))
        {
            // One blocked transfer per item at a time: the only correlation S21F11 carries is the
            // identifier, so two at once would be two senders appending to one buffer. S21F15
            // aborts the one in flight.
            return ValueTask.FromResult(Refuse(ItemTransferGrant.Busy));
        }

        // Reduced rather than refused when it is larger than this store will take, which is the
        // whole of what the echoed BLKSIZE is for.
        var granted = Math.Min(request.BlockSize, MaximumBlockSize);

        _blocked[request.ItemId] = new Blocks(request.DataId, granted, Last: 0, Bytes: []);

        return ValueTask.FromResult(new ItemBlockGrant
        {
            Grant = ItemTransferGrant.Accepted,
            BlockSize = granted,
        });
    }

    /// <inheritdoc />
    public ValueTask<ItemAcknowledgement> SaveBlockAsync(
        string itemId,
        uint blockNumber,
        bool last,
        ItemPayload data,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(data);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_blocked.TryGetValue(itemId, out var blocks))
        {
            return ValueTask.FromResult(ItemAcknowledgement.Denied);
        }

        // In order, and the first block sets the base. Both are this store's rules; the first is
        // forced, because no row carries a block's offset and BLKSIZE is agreed once for the whole
        // transfer - a receiver that took block seven before block six would have nowhere to put
        // it.
        if (blocks.Bytes.Count > 0 && blockNumber != blocks.Last + 1)
        {
            return ValueTask.FromResult(ItemAcknowledgement.Denied);
        }

        if (!TryTakeBytes(data, out var bytes))
        {
            return ValueTask.FromResult(ItemAcknowledgement.Denied);
        }

        // Measured against what was granted, which is the rule stream 13's and stream 15's stores
        // keep about a declared length: a block larger than the size this end agreed to is a
        // sender that ignored S21F10, and only the last one may be shorter.
        if (bytes.Length > blocks.BlockSize || (!last && bytes.Length != blocks.BlockSize))
        {
            return ValueTask.FromResult(ItemAcknowledgement.Denied);
        }

        blocks.Bytes.AddRange(bytes);

        if (!last)
        {
            _blocked[itemId] = blocks with { Last = blockNumber };

            return ValueTask.FromResult(ItemAcknowledgement.Accepted);
        }

        _blocked.TryRemove(itemId, out _);
        _granted.TryRemove(itemId, out _);

        using var assembled = SecsItem.B([.. blocks.Bytes]);

        var payload = ItemPayload.From(assembled);
        var length = (uint)blocks.Bytes.Count;

        _items[itemId] = _items.TryGetValue(itemId, out var held)
            ? held with
            {
                Data = payload,
                What = new Item { Id = itemId, Type = held.What.Type, Length = length },
            }
            : new Held(new Item { Id = itemId, Length = length }, payload, []);

        return ValueTask.FromResult(ItemAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<ItemAcknowledgement> AbortAsync(
        string itemId,
        uint dataId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        cancellationToken.ThrowIfCancellationRequested();

        // A blocked transfer is aborted by the same row, which is the only way out of one: S21F11
        // has no "give up" and a half-received item would otherwise hold the identifier until the
        // process ended. It is answered on its own, because a blocked transfer has no entry in the
        // unblocked grant - S21F9 is a grant of its own.
        var blocked = _blocked.TryRemove(itemId, out _);

        if (!_granted.TryGetValue(itemId, out var granted) || granted != dataId)
        {
            return ValueTask.FromResult(blocked ? ItemAcknowledgement.Accepted : ItemAcknowledgement.Denied);
        }

        // Aborting forgets the grant and keeps whatever is already stored. S21F17 is the message
        // that deletes, and an abort that deleted would be doing its job.
        _granted.TryRemove(itemId, out _);

        return ValueTask.FromResult(ItemAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        cancellationToken.ThrowIfCancellationRequested();

        _granted.TryRemove(itemId, out _);

        return ValueTask.FromResult(
            _items.TryRemove(itemId, out _) ? ItemAcknowledgement.Accepted : ItemAcknowledgement.Denied);
    }

    /// <summary>Counts an arriving item's values, for the length the directory reports.</summary>
    /// <remarks>
    /// The encoded size is not used, deliberately: <c>LENGTH</c> is a <c>U4</c> and the reference
    /// says nothing about what it counts, so this store reports the value count of the item it was
    /// sent and says so rather than quietly measuring a header.
    /// </remarks>
    private static ItemBlockGrant Refuse(ItemTransferGrant grant)
        => new() { Grant = grant, BlockSize = 0 };

    /// <summary>Takes a block's bytes, which is the only reading its own family supports.</summary>
    /// <remarks>
    /// <para>
    /// A block has to be a <c>B</c> and the assembled item is one <c>B</c>, because
    /// <strong><c>ITEMPART</c> is defined as a <c>B</c></strong> - one of the seven <c>ITEM*</c>
    /// definitions this stream never uses. The other reading, each block an item of its own and
    /// the whole a list of them, is a nesting nothing in the reference supports and
    /// <c>ITEMPART</c> contradicts.
    /// </para>
    /// <para>
    /// So blocking carries byte strings and the unblocked S21F7 carries any item. That is a real
    /// difference between the two halves and it is the dictionary's, not this store's: a sender
    /// with a list to move sends it whole.
    /// </para>
    /// </remarks>
    private static bool TryTakeBytes(ItemPayload data, out byte[] bytes)
    {
        bytes = [];

        using var decoded = data.Decode();

        if (decoded is null || decoded.IsList || decoded.Format != SecsFormat.Binary)
        {
            return false;
        }

        bytes = decoded.GetSpan<byte>().ToArray();

        return true;
    }

    private static int Measure(SecsItem item)
    {
        using (item)
        {
            return item.Count;
        }
    }

    /// <summary>A held item: what it is, its contents and its attributes.</summary>
    private sealed record Held(Item What, ItemPayload? Data, IReadOnlyList<ItemAttribute> Attributes);

    /// <summary>A blocked transfer part way through.</summary>
    /// <remarks>
    /// <c>Last</c> is the number of the block that arrived, not a count: the first block sets the
    /// base, because nothing in the reference says whether a block number starts at nought or one.
    /// </remarks>
    private sealed record Blocks(uint DataId, uint BlockSize, uint Last, List<byte> Bytes);
}
