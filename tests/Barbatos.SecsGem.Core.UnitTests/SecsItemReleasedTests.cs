// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;

namespace Barbatos.SecsGem.Core.UnitTests;

/// <summary>An item that has given its memory back says so, and does not read what is there now.</summary>
public sealed class SecsItemReleasedTests
{
    [Fact]
    public void Every_way_to_read_a_released_item_throws()
    {
        var item = Released();
        using var same = SecsItem.U4(7u, 8u);

        Assert.Throws<ObjectDisposedException>(() => item.FirstValue<uint>());
        Assert.Throws<ObjectDisposedException>(() => item.FirstValueOrDefault<uint>());
        Assert.Throws<ObjectDisposedException>(() => item.GetMemory<uint>());
        Assert.Throws<ObjectDisposedException>(() => item.GetSpan<uint>().Length);
        Assert.Throws<ObjectDisposedException>(() => item.TryGetSpan<uint>(out _));
        Assert.Throws<ObjectDisposedException>(() => item.EncodeTo(new ArrayBufferWriter<byte>()));
        Assert.Throws<ObjectDisposedException>(() => item.Equals(same));
        Assert.Throws<ObjectDisposedException>(() => same.Equals(item));

        // What it is and how long it was are its own.
        Assert.Equal((SecsFormat.U4, 2), (item.Format, item.Count));
        Assert.Equal(same.GetHashCode(), item.GetHashCode());
        Assert.True(item.Equals(item));
    }

    [Fact]
    public void A_list_that_is_let_go_of_takes_its_children_with_it()
    {
        var kept = SecsItem.U4(new Lent([7, 8]));

        SecsItem.L(SecsItem.A("text"), SecsItem.L(kept)).Dispose();

        Assert.Throws<ObjectDisposedException>(() => kept.FirstValue<uint>());
    }

    [Fact]
    public void An_item_that_was_decoded_into_the_pool_is_one_of_them()
    {
        using var original = SecsItem.U4([.. Enumerable.Range(0, 300).Select(static one => (uint)one)]);
        var bytes = original.ToByteArray();
        var options = new SecsCodecOptions { PooledPayloadThreshold = 1024 };
        var pooled = SecsItem.Decode(bytes, options);
        var small = SecsItem.Decode(SecsItem.U4(7u).ToByteArray(), options);

        Assert.Equal(original, pooled);
        pooled.Dispose();
        small.Dispose();

        Assert.Throws<ObjectDisposedException>(() => pooled.FirstValue<uint>());

        // One below the threshold never borrowed anything, and is still what it was.
        Assert.Equal(7u, small.FirstValue<uint>());
    }

    [Fact]
    public void The_memory_goes_back_once_however_many_let_go_of_it()
    {
        Lent[] lent = [.. Enumerable.Range(0, 2_000).Select(static _ => new Lent([1]))];
        SecsItem[] items = [.. lent.Select(static one => SecsItem.U4(one))];

        foreach (var item in items)
        {
            using Barrier together = new(2);
            Thread other = new(() => LetGo(item, together));

            other.Start();
            LetGo(item, together);
            other.Join();
        }

        Assert.All(lent, static one => Assert.Equal(1, one.Returned));

        static void LetGo(SecsItem item, Barrier together)
        {
            together.SignalAndWait();
            item.Dispose();
        }
    }

    [Fact]
    public void Nobody_can_read_it_by_the_time_it_goes_back()
    {
        SecsItem? item = null;
        var wasRefused = false;
        Lent lent = new([7]) { WhenReturned = () => wasRefused = Record.Exception(() => item!.FirstValue<uint>()) is ObjectDisposedException };

        item = SecsItem.U4(lent);
        item.Dispose();

        Assert.True(wasRefused);
    }

    private static SecsItem Released()
    {
        var item = SecsItem.U4(new Lent([7, 8]));

        Assert.Equal(7u, item.FirstValue<uint>());
        item.Dispose();
        item.Dispose();

        return item;
    }

    /// <summary>Memory that counts how often it came back.</summary>
    private sealed class Lent(uint[] values) : IMemoryOwner<uint>
    {
        private int _returned;

        public int Returned => Volatile.Read(ref _returned);

        public Action? WhenReturned { get; init; }

        public Memory<uint> Memory => values;

        public void Dispose()
        {
            Interlocked.Increment(ref _returned);
            WhenReturned?.Invoke();
        }
    }
}
