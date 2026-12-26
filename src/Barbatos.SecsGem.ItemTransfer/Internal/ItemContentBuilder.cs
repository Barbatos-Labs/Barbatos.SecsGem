// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>Collects bytes that arrive in pieces of any size into chunks of one size.</summary>
internal sealed class ItemContentBuilder
{
    private readonly List<ReadOnlyMemory<byte>> _full = [];
    private byte[] _last = [];
    private int _used;

    internal long Length { get; private set; }

    internal void Append(ReadOnlySpan<byte> bytes)
    {
        Length += bytes.Length;

        while (!bytes.IsEmpty)
        {
            if (_used == ItemContent.ChunkSize)
            {
                _full.Add(_last);
                _last = [];
                _used = 0;
            }

            var taken = Math.Min(bytes.Length, ItemContent.ChunkSize - _used);

            if (_used + taken > _last.Length)
            {
                // Doubled, so that an item of a few bytes does not cost a whole chunk.
                Array.Resize(ref _last, Math.Min(ItemContent.ChunkSize, Math.Max(_used + taken, _last.Length * 2)));
            }

            bytes[..taken].CopyTo(_last.AsSpan(_used));
            _used += taken;
            bytes = bytes[taken..];
        }
    }

    /// <summary>Whether what was appended last is these bytes.</summary>
    internal bool EndsWith(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > Length)
        {
            return false;
        }

        ReadOnlySpan<byte> tail = _last.AsSpan(0, _used);

        for (var chunk = _full.Count - 1; ; chunk--)
        {
            var compared = Math.Min(tail.Length, bytes.Length);

            if (!tail[^compared..].SequenceEqual(bytes[^compared..]))
            {
                return false;
            }

            bytes = bytes[..^compared];

            if (bytes.IsEmpty)
            {
                return true;
            }

            tail = _full[chunk].Span;
        }
    }

    internal ItemContent Build()
        => Length == 0 ? ItemContent.Empty : new ItemContent([.. _full, _last.AsMemory(0, _used)]);
}
