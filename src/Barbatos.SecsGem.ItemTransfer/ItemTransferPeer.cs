// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>One end of stream 21: it asks for items and sends them, and answers when the other end does.</summary>
/// <remarks>
/// <para>
/// <strong>Both ends are the same type</strong>, because nine of the ten questions of this stream go either
/// way. Only the delete does not, and <see cref="ItemTransferRole"/> says which end may send it.
/// </para>
/// <para>
/// <strong>An item goes whole or in parts.</strong> Whole, it is one message, and
/// <see cref="SecsGemOptions.MaxMessageLength"/> of both ends has to have room for it. In parts it is a
/// message for each, sent once the one before has been answered, and only the item's own size counts.
/// </para>
/// <para>
/// The transport hands a handler one message at a time. A method of this type that is awaited inside a
/// handler of the same connection therefore must not be one that needs another message to arrive:
/// <see cref="RequestInPartsAsync"/> does, and the others do not.
/// </para>
/// </remarks>
public sealed class ItemTransferPeer
{
    /// <summary>What a message has around the fields and the parts: its header, and the lists and codes.</summary>
    private const int Envelope = 128;

    /// <summary>What an item adds to what is in it: a byte for its format and three for its length.</summary>
    private const int ItemHeader = 4;

    private readonly IItemStore _store;
    private readonly HsmsConnection _connection;
    private readonly ItemTransferOptions _options;
    private readonly TimeProvider _clock;
    private readonly ItemArrivals _arrivals;
    private readonly ILogger _logger;
    private readonly HashSet<ItemKey> _leaving = [];

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="role">Which end it is.</param>
    /// <param name="connection">The link.</param>
    /// <param name="store">The items this end has.</param>
    /// <param name="options">How items go in parts. <see langword="null"/> is the defaults.</param>
    /// <param name="timeProvider">The clock. <see langword="null"/> is the machine's.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="role"/> is not one of the two.</exception>
    public ItemTransferPeer(
        ItemTransferRole role,
        HsmsConnection connection,
        IItemStore store,
        ItemTransferOptions? options = null,
        TimeProvider? timeProvider = null,
        ILogger<ItemTransferPeer>? logger = null)
    {
        _ = HandledMessages(role);

        Role = role;
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? new ItemTransferOptions();
        _clock = timeProvider ?? TimeProvider.System;
        _arrivals = new ItemArrivals(_options, _clock);
        _logger = logger ?? NullLogger<ItemTransferPeer>.Instance;
    }

    /// <summary>Gets which end this is.</summary>
    public ItemTransferRole Role { get; }

    private static IReadOnlyList<(byte Stream, byte Function)> HostMessages { get; } =
    [
        (21, 1),    // Item Load Inquire
        (21, 3),    // Item Send
        (21, 5),    // Item Request
        (21, 7),    // Item Type List Request
        (21, 9),    // Supported Item Type List Request
        (21, 13),   // Request Permission To Send Item
        (21, 15),   // Item Request, in parts
        (21, 17),   // Send Item Part
        (21, 19),   // Item Type Feature Support
    ];

    private static IReadOnlyList<(byte Stream, byte Function)> EquipmentMessages { get; } =
        [.. HostMessages, (21, 11)];    // Item Delete

    /// <summary>Gives every primary an end answers.</summary>
    /// <param name="role">Which end.</param>
    /// <returns>Nine for a host, and S21F11 besides for a machine.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="role"/> is not one of the two.</exception>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages(ItemTransferRole role)
        => role switch
        {
            ItemTransferRole.Host => HostMessages,
            ItemTransferRole.Equipment => EquipmentMessages,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, "There are two ends."),
        };

    // ------------------------------------------------------------------ asking

    /// <summary>Asks which types of item the other end has - S21F9, answered by S21F10.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The types.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ItemTypeListing> ListTypesAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(9, "SupportedItemTypeListRequest", null, cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body || !ItemTransferCodec.TryReadList(body[2], isIds: false, out var types))
        {
            throw Unreadable(10);
        }

        var answer = ReadReply(body, 10);

        return new ItemTypeListing { Acknowledgement = answer.Acknowledgement, Error = answer.Error, Types = types };
    }

    /// <summary>Asks which items of one type the other end has - S21F7, answered by S21F8.</summary>
    /// <param name="type">The type. There is no way to ask for all types at once.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The items.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read, an entry in it could not, or it is about another type. A listing without
    /// the entry would say that the item is not there.
    /// </exception>
    public async ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(type);

        using var reply = await AskAsync(7, "ItemTypeListRequest", ItemTransferCodec.Type(type), cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 4 } body
            || !body[3].IsList
            || !ItemTransferCodec.TryReadText(body[2], out var about))
        {
            throw Unreadable(8);
        }

        var answer = ReadReply(body, 8);
        RequireSame("ITEMTYPE", type, about, answer.IsAccepted, 8);

        List<ItemDescription> items = new(body[3].Count);

        foreach (var entry in body[3].Items)
        {
            if (entry is not { IsList: true, Count: 3 }
                || !ItemTransferCodec.TryReadTextOrNumber(entry[0], out var id)
                || !ItemTransferCodec.TryReadLength(entry[1], out var length)
                || !ItemTransferCodec.TryReadText(entry[2], out var version))
            {
                throw Unreadable(8);
            }

            items.Add(new ItemDescription { Type = type, Id = id, Length = length, Version = version });
        }

        return new ItemListing { Acknowledgement = answer.Acknowledgement, Error = answer.Error, Items = items };
    }

    /// <summary>Asks what the other end can do with some types of item - S21F19, answered by S21F20.</summary>
    /// <param name="types">The types. None of them asks about every type it has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>An answer for each type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="types"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>These two messages were added to the standard in 2022, so an older machine answers S9F5.</remarks>
    public async ValueTask<IReadOnlyList<ItemTypeSupport>> GetSupportAsync(
        IReadOnlyList<string> types,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(types);

        using var reply = await AskAsync(
            19,
            "ItemTypeFeatureSupport",
            SecsItem.L([.. types.Select(ItemTransferCodec.Type)]),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true } body)
        {
            throw Unreadable(20);
        }

        List<ItemTypeSupport> read = new(body.Count);

        foreach (var entry in body.Items)
        {
            if (entry is not { IsList: true, Count: 4 }
                || !ItemTransferCodec.TryReadText(entry[2], out var type)
                || !ItemTransferCodec.TryReadCount(entry[3], out var messages))
            {
                throw Unreadable(20);
            }

            var answer = ReadReply(entry, 20);

            read.Add(new ItemTypeSupport
            {
                Type = type,
                Acknowledgement = answer.Acknowledgement,
                Error = answer.Error,
                Messages = (ItemMessages)messages,
            });
        }

        return read;
    }

    /// <summary>Asks whether an item may be sent whole - S21F1, answered by S21F2.</summary>
    /// <param name="item">What would be sent.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks><see cref="SendInPartsAsync"/> asks for itself, and with another message.</remarks>
    public async ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        using var reply = await AskAsync(
            1,
            "ItemLoadInquire",
            SecsItem.L(ItemTransferCodec.Describe(item)),
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, 2);
    }

    /// <summary>Sends an item whole - S21F3, answered by S21F4.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="HsmsMessageTooLongException">The item does not fit in a message of this connection.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// A message too long for the other end closes the link, and this end cannot see how much the other has
    /// room for. <see cref="InquireAsync"/> first, or <see cref="SendInPartsAsync"/>.
    /// </remarks>
    public async ValueTask<ItemReply> SendAsync(Item item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        using var reply = await AskAsync(
            3,
            "ItemSend",
            SecsItem.L([.. ItemTransferCodec.Describe(item.Description), ItemTransferCodec.Parts(item.Content)]),
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, 4);
    }

    /// <summary>Asks for an item, whole - S21F5, answered by S21F6.</summary>
    /// <param name="type">Its type.</param>
    /// <param name="id">Its identifier.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The item, or why there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read, is about another item, or has more or fewer bytes in it than it says.
    /// </exception>
    public async ValueTask<ItemData> RequestAsync(string type, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await AskAsync(5, "ItemRequest", Name(type, id), cancellationToken).ConfigureAwait(false);

        if (ReadGrant(reply, 6, type, id, out var what) is { } refusal)
        {
            return refusal;
        }

        if (!ItemTransferCodec.TryReadParts(reply.Item![6], out var content))
        {
            throw Unreadable(6);
        }

        if ((ulong)content.Length != what.Length)
        {
            throw new SecsException($"S21F6 says item '{id}' has {what.Length} bytes and carries {content.Length}.");
        }

        return ItemData.Found(new Item { Type = type, Id = id, Version = what.Version, Content = content });
    }

    /// <summary>Deletes items of the machine's - S21F11, answered by S21F12.</summary>
    /// <param name="type">Their type.</param>
    /// <param name="ids">Which. There has to be one: <see cref="DeleteAllAsync"/> is another method on purpose.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was not deleted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="ids"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="ids"/> is empty, which on the wire means every item.</exception>
    /// <exception cref="InvalidOperationException">This end is not the host.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another type.</exception>
    public ValueTask<ItemDeletion> DeleteAsync(
        string type,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return ids.Count == 0
            ? throw new ArgumentException("An empty list deletes every item of the type. Call DeleteAllAsync for that.", nameof(ids))
            : DeleteCoreAsync(type, ids, cancellationToken);
    }

    /// <summary>Deletes every item of one type that the machine has - S21F11 with an empty list.</summary>
    /// <param name="type">The type.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was not deleted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">This end is not the host.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another type.</exception>
    public ValueTask<ItemDeletion> DeleteAllAsync(string type, CancellationToken cancellationToken = default)
        => DeleteCoreAsync(type, [], cancellationToken);

    /// <summary>Sends an item in parts - S21F13, then S21F17 for each part.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancellationToken">Cancels the work. The other end is told, if the link is still there.</param>
    /// <returns>
    /// Whether the other end took it: the refusal of the first part that was refused, or the answer to the
    /// last thing sent.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">A reply could not be read.</exception>
    /// <remarks>
    /// A part answered <see cref="ItemAcknowledgement.TryAgain"/> is sent again, as
    /// <see cref="ItemTransferOptions.MaximumRetries"/> and <see cref="ItemTransferOptions.RetryDelay"/> say.
    /// Any other refusal ends it.
    /// </remarks>
    public async ValueTask<ItemReply> SendInPartsAsync(Item item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var count = CountParts(item);

        using (var reply = await AskAsync(
            13,
            "RequestPermissionToSendItem",
            SecsItem.L([.. ItemTransferCodec.Describe(item.Description), ItemTransferCodec.PartCount(count)]),
            cancellationToken).ConfigureAwait(false))
        {
            if (ReadAcknowledgement(reply, 14) is { IsAccepted: false } refusal)
            {
                return refusal;
            }
        }

        return await SendPartsAsync(item, count, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Asks for an item and takes it in parts - S21F15, and then the other end sends S21F17.</summary>
    /// <param name="type">Its type.</param>
    /// <param name="id">Its identifier.</param>
    /// <param name="cancellationToken">Cancels the work. Parts that still come are refused, which ends the transfer.</param>
    /// <returns>The item, or why there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">This end is already waiting for that item.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read or is about another item, the parts were not what it promised, or the other
    /// end gave up.
    /// </exception>
    /// <exception cref="TimeoutException">No part came for as long as <see cref="ItemTransferOptions.PartTimeout"/>.</exception>
    /// <remarks>
    /// The item goes to the caller and not into this end's store. It must not be awaited in a handler of this
    /// connection, which would keep the parts from being read.
    /// </remarks>
    public async ValueTask<ItemData> RequestInPartsAsync(string type, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(id);

        var key = new ItemKey(type, id);
        var arrival = _arrivals.Expect(key);

        try
        {
            using (var reply = await AskAsync(15, "ItemRequestInParts", Name(type, id), cancellationToken).ConfigureAwait(false))
            {
                if (ReadGrant(reply, 16, type, id, out var what) is { } refusal)
                {
                    return refusal;
                }

                if (!ItemTransferCodec.TryReadCount(reply.Item![6], out var count))
                {
                    throw Unreadable(16);
                }

                _arrivals.Describe(arrival, what, count);
            }

            var whole = arrival.Waiter!.Task;

            while (true)
            {
                var left = _options.PartTimeout - _arrivals.Quiet(arrival);

                if (left <= TimeSpan.Zero && !whole.IsCompleted)
                {
                    throw new TimeoutException($"No part of item {key} came for {_options.PartTimeout}.");
                }

                try
                {
                    return ItemData.Found(await whole.WaitAsync(left > TimeSpan.Zero ? left : _options.PartTimeout, _clock, cancellationToken).ConfigureAwait(false));
                }
                catch (TimeoutException)
                {
                    // Parts may have come meanwhile. Then there is more to wait.
                }
            }
        }
        finally
        {
            _arrivals.Forget(key, arrival);
        }
    }

    // ------------------------------------------------------------------ answering

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work. It has to be the one the connection gave the handler: an item sent in parts goes on after this returns, for as long as the link is there.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A body that cannot be read is refused with the code of the field that could not, and a store that
    /// throws is answered <see cref="ItemAcknowledgement.Unspecified"/>.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var function = transaction.F;

        if (!HandledMessages(Role).Contains((transaction.S, function)))
        {
            _logger.LogWarning("S{Stream}F{Function} reached the item transfer handler, which does not answer it.", transaction.S, function);

            return;
        }

        if (function is 5 or 15 && !transaction.ReplyExpected)
        {
            // The item is the answer, or follows it. Nobody asked for one.
            return;
        }

        Reply answer;

        try
        {
            answer = await AnswerAsync(function, transaction.Message.Item, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "S21F{Function} could not be carried out; answering that it failed.", function);

            answer = Refuse(function, transaction.Message.Item, ItemReply.Refused(ItemAcknowledgement.Unspecified, "It failed."));
        }

        using var reply = new SecsMessage(21, (byte)(function + 1), replyExpected: false)
        {
            Name = ReplyName(function),
            Item = answer.Body,
        };

        try
        {
            if (transaction.ReplyExpected)
            {
                await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
            }
        }
        catch when (answer.Leaving is not null)
        {
            Left(ItemKey.Of(answer.Leaving.Description));
            throw;
        }

        if (answer.Leaving is { } leaving)
        {
            // Not awaited: the connection gives its handlers one message at a time, and the other end would
            // have no other question answered until the last part had gone.
            _ = SendAwayAsync(leaving, cancellationToken);
        }
    }

    private async ValueTask<Reply> AnswerAsync(byte function, SecsItem? body, CancellationToken cancellationToken)
        => function switch
        {
            1 => await AnswerInquireAsync(body, cancellationToken).ConfigureAwait(false),
            3 => await AnswerSendAsync(body, cancellationToken).ConfigureAwait(false),
            5 => await AnswerRequestAsync(body, cancellationToken).ConfigureAwait(false),
            7 => await AnswerListAsync(body, cancellationToken).ConfigureAwait(false),
            9 => await AnswerListTypesAsync(cancellationToken).ConfigureAwait(false),
            11 => await AnswerDeleteAsync(body, cancellationToken).ConfigureAwait(false),
            13 => await AnswerInquireInPartsAsync(body, cancellationToken).ConfigureAwait(false),
            15 => await AnswerRequestInPartsAsync(body, cancellationToken).ConfigureAwait(false),
            17 => await AnswerPartAsync(body, cancellationToken).ConfigureAwait(false),
            _ => await AnswerSupportAsync(body, cancellationToken).ConfigureAwait(false),
        };

    private async ValueTask<Reply> AnswerInquireAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (Read(body, 4, out var item) is { } unread)
        {
            return Refuse(1, body, unread);
        }

        // Said here, because an S21F3 longer than this closes the link instead of being refused.
        return item.Length + (ulong)Overhead(item) > (ulong)_connection.MaxMessageLength
            ? Refuse(1, body, ItemReply.Refused(
                ItemAcknowledgement.TooLarge,
                $"A message here has at most {_connection.MaxMessageLength} bytes. Send the item in parts, with S21F13."))
            : Write(await _store.InquireAsync(item, cancellationToken).ConfigureAwait(false));
    }

    private async ValueTask<Reply> AnswerSendAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (Read(body, 5, out var item) is { } unread)
        {
            return Refuse(3, body, unread);
        }

        if (!ItemTransferCodec.TryReadParts(body![4], out var content))
        {
            return Refuse(3, body, ItemReply.Refused(ItemAcknowledgement.InvalidPart, "An ITEMPART could not be read."));
        }

        return (ulong)content.Length != item.Length
            ? Refuse(3, body, ItemReply.Refused(
                ItemAcknowledgement.InvalidContent,
                $"The parts add up to {content.Length} bytes, and the item has {item.Length}."))
            : Write(await _store.SaveAsync(
                new Item { Type = item.Type, Id = item.Id, Version = item.Version, Content = content },
                cancellationToken).ConfigureAwait(false));
    }

    private async ValueTask<Reply> AnswerRequestAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (ReadName(body, out var key) is { } unread)
        {
            return Refuse(5, body, unread);
        }

        var found = await _store.GetAsync(key.Type, key.Id, cancellationToken).ConfigureAwait(false);

        if (!found.IsAccepted)
        {
            return Refuse(5, body, Refusal(found));
        }

        var what = found.Item.Description;
        var length = found.Item.Content.Length + ((long)found.Item.Content.Chunks.Count * ItemHeader) + Overhead(what);

        // The end that asked is waiting. A reply longer than the link takes would never reach it.
        return length > _connection.MaxMessageLength
            ? Refuse(5, body, ItemReply.Refused(
                ItemAcknowledgement.TooLarge,
                $"The item does not fit in a message of {_connection.MaxMessageLength} bytes. Ask for it in parts, with S21F15."))
            : new Reply(WriteGrant(ItemReply.Accepted, what, ItemTransferCodec.Parts(found.Item.Content)));
    }

    private async ValueTask<Reply> AnswerRequestInPartsAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (ReadName(body, out var key) is { } unread)
        {
            return Refuse(15, body, unread);
        }

        lock (_leaving)
        {
            if (!_leaving.Add(key))
            {
                return Refuse(15, body, ItemReply.Refused(ItemAcknowledgement.Busy, "That item is on its way already."));
            }
        }

        var isLeaving = false;

        try
        {
            var found = await _store.GetAsync(key.Type, key.Id, cancellationToken).ConfigureAwait(false);

            if (!found.IsAccepted)
            {
                return Refuse(15, body, Refusal(found));
            }

            isLeaving = true;

            return new Reply(
                WriteGrant(ItemReply.Accepted, found.Item.Description, ItemTransferCodec.PartCount(CountParts(found.Item))),
                found.Item);
        }
        finally
        {
            if (!isLeaving)
            {
                Left(key);
            }
        }
    }

    private async ValueTask<Reply> AnswerListAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is null || !ItemTransferCodec.TryReadText(body, out var type))
        {
            return Refuse(7, body, ItemReply.Refused(ItemAcknowledgement.InvalidType, "ITEMTYPE could not be read."));
        }

        var listing = await _store.ListAsync(type, cancellationToken).ConfigureAwait(false);

        return new Reply(SecsItem.L(
            ItemTransferCodec.Acknowledgement(listing.Acknowledgement),
            ItemTransferCodec.Error(listing.Error),
            ItemTransferCodec.Type(type),
            SecsItem.L([.. listing.Items.Select(static item => SecsItem.L(
                ItemTransferCodec.Id(item.Id),
                ItemTransferCodec.Length(item.Length),
                ItemTransferCodec.Version(item.Version)))])));
    }

    private async ValueTask<Reply> AnswerListTypesAsync(CancellationToken cancellationToken)
    {
        var types = await _store.GetTypesAsync(cancellationToken).ConfigureAwait(false);

        return new Reply(SecsItem.L(
            ItemTransferCodec.Acknowledgement(ItemAcknowledgement.Accepted),
            ItemTransferCodec.Error(string.Empty),
            SecsItem.L([.. types.Select(static type => ItemTransferCodec.Type(type.Name))])));
    }

    private async ValueTask<Reply> AnswerDeleteAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 2 } || !ItemTransferCodec.TryReadText(body[0], out var type))
        {
            return Refuse(11, body, ItemReply.Refused(ItemAcknowledgement.InvalidType, "ITEMTYPE could not be read."));
        }

        if (!ItemTransferCodec.TryReadList(body[1], isIds: true, out var ids))
        {
            // Nothing is deleted. Without the entry the list might be empty, and that is every item.
            return Refuse(11, body, ItemReply.Refused(ItemAcknowledgement.InvalidId, "An ITEMID could not be read."));
        }

        var deletion = await _store.DeleteAsync(type, ids.Count == 0 ? null : ids, cancellationToken).ConfigureAwait(false);

        return new Reply(SecsItem.L(
            ItemTransferCodec.Acknowledgement(deletion.Acknowledgement),
            ItemTransferCodec.Type(type),
            SecsItem.L([.. deletion.Failures.Select(static failure => SecsItem.L(
                ItemTransferCodec.Id(failure.Id),
                ItemTransferCodec.Acknowledgement(failure.Acknowledgement),
                ItemTransferCodec.Error(failure.Error)))])));
    }

    private async ValueTask<Reply> AnswerInquireInPartsAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (Read(body, 5, out var item) is { } unread)
        {
            return Refuse(13, body, unread);
        }

        if (!ItemTransferCodec.TryReadCount(body![4], out var count))
        {
            return Refuse(13, body, ItemReply.Refused(ItemAcknowledgement.InvalidPart, "ITEMPARTCOUNT could not be read."));
        }

        var answer = await _store.InquireAsync(item, cancellationToken).ConfigureAwait(false);

        return Write(answer.IsAccepted ? _arrivals.Open(item, count) : answer);
    }

    private async ValueTask<Reply> AnswerPartAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (Read(body, 8, out var item) is { } unread)
        {
            return Refuse(17, body, unread);
        }

        if (!ItemTransferCodec.TryReadCount(body![4], out var index)
            || !ItemTransferCodec.TryReadCount(body[5], out var count)
            || !ItemTransferCodec.TryReadLength(body[6], out var length)
            || !ItemTransferCodec.TryReadPart(body[7], out var bytes)
            || length != (ulong)bytes.Length)
        {
            var why = ItemReply.Refused(ItemAcknowledgement.InvalidPart, "The part could not be read, or is not as long as it says.");
            _arrivals.Break(ItemKey.Of(item), why);

            return Refuse(17, body, why);
        }

        var answer = _arrivals.Take(new ItemPart { Of = item, Index = index, Count = count, Bytes = bytes }, out var whole);

        if (whole is null)
        {
            return answer.IsAccepted ? Write(answer) : Refuse(17, body, answer);
        }

        try
        {
            answer = await _store.SaveAsync(whole, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Item {Item} arrived whole and could not be kept.", ItemKey.Of(item));

            answer = ItemReply.Refused(ItemAcknowledgement.Unspecified, "The item could not be kept.");
        }

        _arrivals.Remember(item, count, answer);

        return Write(answer);
    }

    private async ValueTask<Reply> AnswerSupportAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true })
        {
            return Refuse(19, body, ItemReply.Refused(ItemAcknowledgement.InvalidType, "The list of types could not be read."));
        }

        var known = await _store.GetTypesAsync(cancellationToken).ConfigureAwait(false);

        return new Reply(body.Count == 0
            ? SecsItem.L([.. known.Select(type => WriteSupport(type.Name, type))])
            : SecsItem.L([.. body.Items.ToArray().Select(entry => ItemTransferCodec.TryReadText(entry, out var name)
                ? WriteSupport(name, known.FirstOrDefault(type => type.Name == name))
                : WriteSupport(string.Empty, null))]));
    }

    private SecsItem WriteSupport(string name, ItemType? type)
    {
        const ItemMessages Reading = ItemMessages.Request | ItemMessages.List | ItemMessages.ListTypes | ItemMessages.RequestInParts;
        const ItemMessages Writing = ItemMessages.Inquire | ItemMessages.Send | ItemMessages.InquireInParts | ItemMessages.SendPart;

        var messages = type switch
        {
            null => ItemMessages.None,
            { IsReadOnly: true } => Reading,
            _ when Role is ItemTransferRole.Equipment => Reading | Writing | ItemMessages.Delete,
            _ => Reading | Writing,
        };

        return SecsItem.L(
            ItemTransferCodec.Acknowledgement(type is null ? ItemAcknowledgement.InvalidType : ItemAcknowledgement.Accepted),
            ItemTransferCodec.Error(type is null ? "There is no such item type here." : string.Empty),
            ItemTransferCodec.Type(name),
            SecsItem.U4((uint)messages).Named("ITEMTYPESUPPORT"));
    }

    /// <summary>Writes the refusal of any of the ten, addressed with as much of the request as could be read.</summary>
    private Reply Refuse(byte function, SecsItem? body, ItemReply why)
    {
        _logger.LogWarning("S21F{Function} is refused with {Code}. {Reason}", function, why.Acknowledgement, why.Error);

        ItemKey key = default;

        if (function is 5 or 15)
        {
            _ = ReadName(body, out key);
        }

        var type = function switch
        {
            7 when body is not null && ItemTransferCodec.TryReadText(body, out var text) => text,
            11 when body is { IsList: true, Count: > 0 } && ItemTransferCodec.TryReadText(body[0], out var text) => text,
            _ => string.Empty,
        };

        return function switch
        {
            5 => new Reply(WriteGrant(why, new ItemDescription { Type = key.Type, Id = key.Id }, SecsItem.L())),
            15 => new Reply(WriteGrant(why, new ItemDescription { Type = key.Type, Id = key.Id }, ItemTransferCodec.PartCount(0))),
            7 => new Reply(SecsItem.L(ItemTransferCodec.Acknowledgement(why.Acknowledgement), ItemTransferCodec.Error(why.Error), ItemTransferCodec.Type(type), SecsItem.L())),
            9 => new Reply(SecsItem.L(ItemTransferCodec.Acknowledgement(why.Acknowledgement), ItemTransferCodec.Error(why.Error), SecsItem.L())),
            11 => new Reply(SecsItem.L(ItemTransferCodec.Acknowledgement(why.Acknowledgement), ItemTransferCodec.Type(type), SecsItem.L())),
            19 => new Reply(SecsItem.L(SecsItem.L(
                ItemTransferCodec.Acknowledgement(why.Acknowledgement),
                ItemTransferCodec.Error(why.Error),
                ItemTransferCodec.Type(string.Empty),
                SecsItem.U4(0).Named("ITEMTYPESUPPORT")))),
            _ => Write(why),
        };
    }

    // ------------------------------------------------------------------ parts, leaving

    /// <summary>How many parts an item goes in. One with nothing in it goes in one, which is empty.</summary>
    private uint CountParts(Item item) => (uint)Math.Max(1, (item.Content.Length + _options.PartSize - 1) / _options.PartSize);

    /// <summary>Sends an item the other end asked for. Nobody is waiting, so what goes wrong is logged.</summary>
    private async Task SendAwayAsync(Item item, CancellationToken cancellationToken)
    {
        // Off the loop that is running the handler before anything here can take time.
        await Task.Yield();

        var key = ItemKey.Of(item.Description);

        try
        {
            var reply = await SendPartsAsync(item, CountParts(item), cancellationToken).ConfigureAwait(false);

            if (!reply.IsAccepted)
            {
                _logger.LogWarning("The other end asked for item {Item} and refused it with {Code}. {Reason}", key, reply.Acknowledgement, reply.Error);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Item {Item} was not sent to its end.", key);
        }
        finally
        {
            Left(key);
        }
    }

    private void Left(ItemKey key)
    {
        lock (_leaving)
        {
            _leaving.Remove(key);
        }
    }

    private async ValueTask<ItemReply> SendPartsAsync(Item item, uint count, CancellationToken cancellationToken)
    {
        var what = item.Description;

        try
        {
            var reply = ItemReply.Accepted;

            for (uint index = 1; index <= count && reply.IsAccepted; index++)
            {
                var offset = (index - 1L) * _options.PartSize;
                var length = (int)Math.Min(_options.PartSize, item.Content.Length - offset);

                reply = await SendPartAsync(what, index, count, item.Content.Slice(offset, length), cancellationToken).ConfigureAwait(false);
            }

            if (!reply.IsAccepted)
            {
                await GiveUpAsync(what, count).ConfigureAwait(false);

                return reply;
            }

            return _options.SendsMarkers
                ? await SendPartAsync(what, ItemPart.Done, count, default, cancellationToken).ConfigureAwait(false)
                : reply;
        }
        catch
        {
            // Not awaited: whoever cancelled this should not wait for another answer.
            _ = GiveUpAsync(what, count);
            throw;
        }
    }

    private async ValueTask<ItemReply> SendPartAsync(
        ItemDescription what,
        uint index,
        uint count,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken)
    {
        for (var retries = 0; ; retries++)
        {
            using var reply = await AskAsync(
                17,
                "SendItemPart",
                SecsItem.L(
                [
                    .. ItemTransferCodec.Describe(what),
                    SecsItem.U4(index).Named("ITEMINDEX"),
                    ItemTransferCodec.PartCount(count),
                    SecsItem.U4((uint)bytes.Length).Named("ITEMPARTLENGTH"),
                    ItemTransferCodec.Part(bytes),
                ]),
                cancellationToken).ConfigureAwait(false);

            var answer = ReadAcknowledgement(reply, 18);

            if (answer.Acknowledgement is not ItemAcknowledgement.TryAgain || retries >= _options.MaximumRetries)
            {
                return answer;
            }

            await Task.Delay(_options.RetryDelay, _clock, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task GiveUpAsync(ItemDescription what, uint count)
    {
        if (!_options.SendsMarkers || !_connection.IsSelected)
        {
            return;
        }

        try
        {
            _ = await SendPartAsync(what, ItemPart.GivenUp, count, default, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "The other end could not be told that item {Item} is given up.", ItemKey.Of(what));
        }
    }

    // ------------------------------------------------------------------ bodies

    private static Reply Write(ItemReply answer)
        => new(SecsItem.L(ItemTransferCodec.Acknowledgement(answer.Acknowledgement), ItemTransferCodec.Error(answer.Error)));

    private static SecsItem WriteGrant(ItemReply answer, ItemDescription what, SecsItem last)
        => SecsItem.L(
        [
            ItemTransferCodec.Acknowledgement(answer.Acknowledgement),
            ItemTransferCodec.Error(answer.Error),
            .. ItemTransferCodec.Describe(what),
            last,
        ]);

    private static SecsItem Name(string type, string id) => SecsItem.L(ItemTransferCodec.Type(type), ItemTransferCodec.Id(id));

    /// <summary>How long a message about an item is without what is in the item.</summary>
    private static int Overhead(ItemDescription item) => Envelope + item.Type.Length + item.Id.Length + item.Version.Length;

    private static ItemReply Refusal(ItemData answer)
        => ItemReply.Refused(
            answer.Acknowledgement is ItemAcknowledgement.Accepted ? ItemAcknowledgement.Unspecified : answer.Acknowledgement,
            answer.Error);

    /// <summary>Reads what an item is from the front of a body of so many entries.</summary>
    private static ItemReply? Read(SecsItem? body, int count, out ItemDescription item)
    {
        if (body is { IsList: true } && body.Count == count)
        {
            return ItemTransferCodec.ReadDescription(body, 0, out item);
        }

        item = new ItemDescription { Type = string.Empty, Id = string.Empty };

        return ItemReply.Refused(ItemAcknowledgement.Unspecified, $"The body is not a list of {count}.");
    }

    private static ItemReply? ReadName(SecsItem? body, out ItemKey key)
    {
        key = new ItemKey(string.Empty, string.Empty);

        if (body is not { IsList: true, Count: 2 })
        {
            return ItemReply.Refused(ItemAcknowledgement.Unspecified, "The body is not a list of 2.");
        }

        var refusal = ItemTransferCodec.ReadName(body, 0, out var type, out var id);
        key = new ItemKey(type, id);

        return refusal;
    }

    private async ValueTask<SecsMessage> AskAsync(byte function, string name, SecsItem? body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(21, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<ItemDeletion> DeleteCoreAsync(string type, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (Role is not ItemTransferRole.Host)
        {
            throw new InvalidOperationException("Only a host deletes items: S21F11 goes from the host to the machine.");
        }

        using var reply = await AskAsync(
            11,
            "ItemDelete",
            SecsItem.L(ItemTransferCodec.Type(type), SecsItem.L([.. ids.Select(ItemTransferCodec.Id)])),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body
            || !body[2].IsList
            || !ItemTransferCodec.TryReadCode(body[0], out var code)
            || !ItemTransferCodec.TryReadText(body[1], out var about))
        {
            throw Unreadable(12);
        }

        var acknowledgement = Fold(code, 12);
        RequireSame("ITEMTYPE", type, about, acknowledgement is ItemAcknowledgement.Accepted, 12);

        List<ItemFailure> failures = new(body[2].Count);

        foreach (var entry in body[2].Items)
        {
            if (entry is not { IsList: true, Count: 3 }
                || !ItemTransferCodec.TryReadTextOrNumber(entry[0], out var id)
                || !ItemTransferCodec.TryReadCode(entry[1], out var why)
                || !ItemTransferCodec.TryReadTextOrNumber(entry[2], out var error))
            {
                throw Unreadable(12);
            }

            failures.Add(new ItemFailure { Id = id, Acknowledgement = Fold(why, 12), Error = error });
        }

        return new ItemDeletion { Acknowledgement = acknowledgement, Failures = failures };
    }

    /// <summary>Reads the front of an S21F6 or an S21F16.</summary>
    /// <returns>The refusal, or null when the answer was yes and says what the item is.</returns>
    private ItemData? ReadGrant(SecsMessage reply, int function, string type, string id, out ItemDescription what)
    {
        if (reply.Item is not { IsList: true, Count: 7 } body)
        {
            throw Unreadable(function);
        }

        var answer = ReadReply(body, function);
        var unread = ItemTransferCodec.ReadDescription(body, 2, out what);

        if (answer.IsAccepted && unread is not null)
        {
            throw Unreadable(function);
        }

        RequireSame("ITEMTYPE", type, what.Type, answer.IsAccepted, function);
        RequireSame("ITEMID", id, what.Id, answer.IsAccepted, function);

        // The names as this end asked them, so that a machine that pads what it echoes is no other item.
        what = what with { Type = type, Id = id };

        return answer.IsAccepted ? null : ItemData.Refused(answer.Acknowledgement, answer.Error);
    }

    private ItemReply ReadAcknowledgement(SecsMessage reply, int function)
        => reply.Item is { IsList: true, Count: 2 } body ? ReadReply(body, function) : throw Unreadable(function);

    /// <summary>Reads the code and the words at the front of a reply.</summary>
    private ItemReply ReadReply(SecsItem body, int function)
        => ItemTransferCodec.TryReadCode(body[0], out var code) && ItemTransferCodec.TryReadTextOrNumber(body[1], out var error)
            ? new ItemReply { Acknowledgement = Fold(code, function), Error = error }
            : throw Unreadable(function);

    private ItemAcknowledgement Fold(byte code, int function)
    {
        var acknowledgement = (ItemAcknowledgement)code;

        if (Enum.IsDefined(acknowledgement))
        {
            return acknowledgement;
        }

        _logger.LogWarning("S21F{Function} carried ITEMACK {Code}, which has no name here. It is taken as a refusal.", function, code);

        return ItemAcknowledgement.Unspecified;
    }

    /// <summary>Refuses an answer about something else. A refusal may leave the name out.</summary>
    private static void RequireSame(string field, string asked, string given, bool isAccepted, int function)
    {
        if (asked.TrimEnd() != given.TrimEnd() && (isAccepted || given.Length > 0))
        {
            throw new SecsException($"S21F{function} is about {field} '{given}', and the question was about '{asked}'.");
        }
    }

    private static SecsException Unreadable(int function) => new($"S21F{function} arrived with a body this end could not read.");

    private static string ReplyName(byte function)
        => function switch
        {
            1 => "ItemLoadGrant",
            3 => "ItemSendAcknowledge",
            5 => "ItemData",
            7 => "ItemTypeListResults",
            9 => "SupportedItemTypeListResults",
            11 => "ItemDeleteAcknowledge",
            13 => "GrantPermissionToSendItem",
            15 => "ItemRequestInPartsGrant",
            17 => "SendItemPartAcknowledge",
            _ => "ItemTypeFeatureSupportResults",
        };

    /// <summary>What is answered, and the item that follows the answer in parts.</summary>
    private readonly record struct Reply(SecsItem Body, Item? Leaving = null);
}
