// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Text;

namespace Barbatos.SecsGem.Internal;

/// <summary>Bytes of any number, kept in chunks of one size.</summary>
/// <remarks>
/// <para>
/// Compile-linked into the packages that move files, whose public types wrap it. A file can be a hundred
/// megabytes, and in chunks no array of it reaches the large object heap. Every chunk is full except the last.
/// </para>
/// <para>It owns its bytes: everything that makes one copies what it is given.</para>
/// </remarks>
internal sealed class ChunkedBytes
{
    /// <summary>How many bytes a full chunk has.</summary>
    internal const int ChunkSize = 65_536;

    internal ChunkedBytes(IReadOnlyList<ReadOnlyMemory<byte>> chunks)
    {
        Chunks = chunks;
        Length = chunks.Sum(static chunk => (long)chunk.Length);
    }

    internal static ChunkedBytes Empty { get; } = new([]);

    internal long Length { get; }

    /// <summary>Gets the bytes, in order. There are no chunks when there are no bytes.</summary>
    internal IReadOnlyList<ReadOnlyMemory<byte>> Chunks { get; }

    internal static ChunkedBytes From(ReadOnlySpan<byte> bytes)
    {
        var builder = new ChunkedBytesBuilder();
        builder.Append(bytes);

        return builder.Build();
    }

    /// <summary>Reads a stream to its end, and leaves it open.</summary>
    internal static async ValueTask<ChunkedBytes> ReadFromAsync(Stream source, CancellationToken cancellationToken)
    {
        var builder = new ChunkedBytesBuilder();
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);

        try
        {
            int read;

            while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                builder.Append(buffer.AsSpan(0, read));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return builder.Build();
    }

    /// <summary>Writes every byte to a stream, and leaves it open.</summary>
    internal async ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken)
    {
        foreach (var chunk in Chunks)
        {
            await destination.WriteAsync(chunk, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Copies the bytes from one place on, as many as there is room for.</summary>
    internal void CopyTo(long offset, Span<byte> destination)
    {
        var chunk = (int)(offset / ChunkSize);
        var at = (int)(offset % ChunkSize);

        while (!destination.IsEmpty && chunk < Chunks.Count)
        {
            var source = Chunks[chunk++].Span[at..];
            var taken = Math.Min(source.Length, destination.Length);

            source[..taken].CopyTo(destination);
            destination = destination[taken..];
            at = 0;
        }
    }

    /// <summary>Gives part of the bytes, and copies them only when they lie across two chunks.</summary>
    internal ReadOnlyMemory<byte> Slice(long offset, int length)
    {
        if (TryGetSlice(offset, length, out var bytes))
        {
            return bytes;
        }

        var joined = new byte[length];
        CopyTo(offset, joined);

        return joined;
    }

    /// <summary>Gives part of the bytes if they are in one chunk.</summary>
    internal bool TryGetSlice(long offset, int length, out ReadOnlyMemory<byte> bytes)
    {
        bytes = default;

        if (length == 0)
        {
            return true;
        }

        var chunk = Chunks[(int)(offset / ChunkSize)];
        var at = (int)(offset % ChunkSize);

        if (at + length > chunk.Length)
        {
            return false;
        }

        bytes = chunk.Slice(at, length);

        return true;
    }

    /// <summary>Reads the bytes as UTF-8.</summary>
    internal string GetText()
    {
        var decoder = Encoding.UTF8.GetDecoder();
        var text = new StringBuilder();
        var characters = ArrayPool<char>.Shared.Rent(Encoding.UTF8.GetMaxCharCount(ChunkSize));

        try
        {
            for (var i = 0; i < Chunks.Count; i++)
            {
                text.Append(characters, 0, decoder.GetChars(Chunks[i].Span, characters, flush: i == Chunks.Count - 1));
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(characters);
        }

        return text.ToString();
    }
}
