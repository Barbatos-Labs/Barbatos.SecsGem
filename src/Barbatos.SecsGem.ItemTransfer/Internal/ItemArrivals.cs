// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>The items that are arriving in parts, and what became of the last few that did.</summary>
/// <remarks>
/// <para>
/// An item is here because its sender asked and was told yes, or because this end asked for it. Either way
/// the parts come one at a time and in order. A part this end refuses ends the transfer: E5's other choice,
/// asking for the same part again, is for an end that could not take it just then, and this one always can.
/// </para>
/// <para>
/// <strong>A part that comes twice is one part.</strong> Its sender did not see the answer and sent it
/// again, so it is answered yes and not added a second time.
/// </para>
/// </remarks>
internal sealed class ItemArrivals(ItemTransferOptions options, TimeProvider clock)
{
    private const int Remembered = 16;

    private readonly Dictionary<ItemKey, Arrival> _arriving = [];
    private readonly LinkedList<(ItemDescription Item, uint Count, ItemReply Reply)> _ended = [];

#if NET9_0_OR_GREATER
    private readonly System.Threading.Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    /// <summary>Makes a place for an item somebody wants to send.</summary>
    /// <remarks>A sender that asks again about the same item has begun again, and what it had sent is dropped.</remarks>
    internal ItemReply Open(ItemDescription item, uint count)
    {
        if (count == 0 && item.Length > 0)
        {
            return ItemReply.Refused(ItemAcknowledgement.InvalidPart, $"{item.Length} bytes cannot come in no parts.");
        }

        var key = ItemKey.Of(item);

        lock (_lock)
        {
            if (_arriving.TryGetValue(key, out var held) && held.IsWanted)
            {
                return ItemReply.Refused(ItemAcknowledgement.Busy, "This end has asked for that item and it is on its way.");
            }

            foreach (var (stale, _) in _arriving.Where(one => !one.Value.IsWanted && clock.GetElapsedTime(one.Value.Touched) >= options.PartTimeout).ToArray())
            {
                _arriving.Remove(stale);
            }

            _arriving.Remove(key);

            if (_arriving.Values.Count(static one => !one.IsWanted) >= options.MaximumArriving)
            {
                return ItemReply.Refused(ItemAcknowledgement.Busy, $"{options.MaximumArriving} items are arriving already.");
            }

            _arriving.Add(key, new Arrival(null) { Item = item, Count = count, Touched = clock.GetTimestamp() });

            return ItemReply.Accepted;
        }
    }

    /// <summary>Makes a place for an item this end is about to ask for.</summary>
    /// <remarks>Before the question is sent, because the first part can be here before the answer has been read.</remarks>
    internal Arrival Expect(ItemKey key)
    {
        var arrival = new Arrival(new TaskCompletionSource<Item>(TaskCreationOptions.RunContinuationsAsynchronously))
        {
            Touched = clock.GetTimestamp(),
        };

        lock (_lock)
        {
            if (_arriving.TryGetValue(key, out var held) && held.IsWanted)
            {
                throw new InvalidOperationException($"Item {key} has been asked for already and is on its way.");
            }

            _arriving[key] = arrival;
        }

        return arrival;
    }

    /// <summary>Records what the other end said it is about to send.</summary>
    /// <exception cref="SecsException">Parts of something else have arrived already.</exception>
    internal void Describe(Arrival arrival, ItemDescription item, uint count)
    {
        lock (_lock)
        {
            if (arrival.Item is not null && (arrival.Item != item || arrival.Count != count))
            {
                throw new SecsException("S21F16 describes another item than the parts that came with it.");
            }

            if (count == 0 && item.Length > 0)
            {
                throw new SecsException($"S21F16 promises {item.Length} bytes in no parts.");
            }

            arrival.Item = item;
            arrival.Count = count;
            arrival.Touched = clock.GetTimestamp();

            if (count == 0)
            {
                Complete(ItemKey.Of(item), arrival);
            }
        }
    }

    /// <summary>Gives up on an item this end asked for.</summary>
    internal void Forget(ItemKey key, Arrival arrival)
    {
        lock (_lock)
        {
            if (_arriving.TryGetValue(key, out var held) && ReferenceEquals(held, arrival))
            {
                _arriving.Remove(key);
            }
        }
    }

    /// <summary>Ends a transfer one of whose parts could not be read.</summary>
    internal void Break(ItemKey key, ItemReply why)
    {
        lock (_lock)
        {
            if (_arriving.Remove(key, out var arrival))
            {
                arrival.Waiter?.TrySetException(new SecsException($"Item {key} did not arrive whole. {why.Error}"));
            }
        }
    }

    /// <summary>How long it is since anything was heard of an item.</summary>
    internal TimeSpan Quiet(Arrival arrival)
    {
        lock (_lock)
        {
            return clock.GetElapsedTime(arrival.Touched);
        }
    }

    /// <summary>Takes a part.</summary>
    /// <param name="part">The part.</param>
    /// <param name="whole">
    /// The item, when this was its last part and nobody here is waiting for it. It has to be kept, and
    /// <see cref="Remember"/> told what came of that.
    /// </param>
    internal ItemReply Take(ItemPart part, out Item? whole)
    {
        whole = null;

        var key = ItemKey.Of(part.Of);

        lock (_lock)
        {
            if (!_arriving.TryGetValue(key, out var arrival))
            {
                return Repeated(part) ?? (part.Index == ItemPart.GivenUp
                    ? ItemReply.Accepted
                    : ItemReply.Refused(ItemAcknowledgement.PermissionDenied, "Nobody asked whether that item may be sent."));
            }

            if (part.Index == ItemPart.GivenUp)
            {
                _arriving.Remove(key);
                arrival.Waiter?.TrySetException(new SecsException($"The other end gave up sending item {key}."));

                return ItemReply.Accepted;
            }

            // The parts can be here before the S21F16 that promised them. Then the first says what it is of.
            arrival.Item ??= part.Of;
            arrival.Count ??= part.Count;
            arrival.Touched = clock.GetTimestamp();

            if (Add(arrival, part) is { } refusal)
            {
                _arriving.Remove(key);
                arrival.Waiter?.TrySetException(new SecsException($"Item {key} did not arrive whole. {refusal.Error}"));

                return refusal;
            }

            if (arrival.Next <= arrival.Count)
            {
                return ItemReply.Accepted;
            }

            whole = Complete(key, arrival);

            return ItemReply.Accepted;
        }
    }

    /// <summary>Records what became of an item that arrived, for a sender that asks again.</summary>
    internal void Remember(ItemDescription item, uint count, ItemReply reply)
    {
        lock (_lock)
        {
            for (var one = _ended.First; one is not null; one = one.Next)
            {
                if (ItemKey.Of(one.Value.Item) == ItemKey.Of(item))
                {
                    _ended.Remove(one);
                    break;
                }
            }

            _ended.AddLast((item, count, reply));

            if (_ended.Count > Remembered)
            {
                _ended.RemoveFirst();
            }
        }
    }

    private static ItemReply? Add(Arrival arrival, ItemPart part)
    {
        if (part.Of != arrival.Item || part.Count != arrival.Count)
        {
            return ItemReply.Refused(ItemAcknowledgement.InvalidPart, "The part is of another item than the one agreed.");
        }

        if (part.Index == arrival.Next - 1 && arrival.LastLength == part.Bytes.Length && arrival.Bytes.EndsWith(part.Bytes.Span))
        {
            return null;
        }

        if (part.Index != arrival.Next)
        {
            // A done that comes with parts missing is here too, and so is one of an item of no parts.
            return arrival.Count == 0 && part.Index == ItemPart.Done
                ? null
                : ItemReply.Refused(ItemAcknowledgement.InvalidPart, $"Part {part.Index} came where part {arrival.Next} of {arrival.Count} was due.");
        }

        arrival.Bytes.Append(part.Bytes.Span);
        arrival.LastLength = part.Bytes.Length;
        arrival.Next++;

        var length = (ulong)arrival.Bytes.Length;

        return length > part.Of.Length || (arrival.Next > arrival.Count && length < part.Of.Length)
            ? ItemReply.Refused(ItemAcknowledgement.InvalidContent, $"The parts add up to {length} bytes, and the item has {part.Of.Length}.")
            : null;
    }

    /// <summary>Hands a whole item to whoever is waiting for it, or back to the caller when nobody is.</summary>
    private Item? Complete(ItemKey key, Arrival arrival)
    {
        var item = new Item
        {
            Type = arrival.Item!.Type,
            Id = arrival.Item.Id,
            Version = arrival.Item.Version,
            Content = new ItemContent(arrival.Bytes.Build()),
        };

        _arriving.Remove(key);

        if (arrival.Waiter is null)
        {
            return item;
        }

        arrival.Waiter.TrySetResult(item);
        Remember(arrival.Item, arrival.Count!.Value, ItemReply.Accepted);

        return null;
    }

    /// <summary>Answers the last part when it comes twice, and the done that follows it.</summary>
    private ItemReply? Repeated(ItemPart part)
    {
        foreach (var (item, count, reply) in _ended)
        {
            if (item == part.Of && count == part.Count && (part.Index == count || part.Index == ItemPart.Done))
            {
                return reply;
            }
        }

        return null;
    }

    /// <summary>One item that is arriving.</summary>
    internal sealed class Arrival(TaskCompletionSource<Item>? waiter)
    {
        /// <summary>Whether this end asked for it.</summary>
        internal bool IsWanted => Waiter is not null;

        internal TaskCompletionSource<Item>? Waiter { get; } = waiter;

        internal ChunkedBytesBuilder Bytes { get; } = new();

        internal ItemDescription? Item { get; set; }

        internal uint? Count { get; set; }

        /// <summary>The number of the part that is due. It counts past the last one, and so is wider than they are.</summary>
        internal ulong Next { get; set; } = 1;

        internal int LastLength { get; set; } = -1;

        internal long Touched { get; set; }
    }
}
