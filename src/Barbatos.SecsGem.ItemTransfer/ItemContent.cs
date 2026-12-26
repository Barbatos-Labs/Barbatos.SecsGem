// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Text;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>The bytes of an item, kept in chunks.</summary>
/// <remarks>
/// <para>
/// An item is a file and can be a hundred megabytes. It is kept in chunks of <see cref="ChunkSize"/> so that
/// no array of it reaches the large object heap, and so that a chunk can go out as one part of a message
/// without being copied. Every chunk is full except the last.
/// </para>
/// <para>
/// It owns its bytes: everything that makes one copies what it is given.
/// </para>
/// </remarks>
public sealed class ItemContent
{
    /// <summary>How many bytes a full chunk has.</summary>
    public const int ChunkSize = 65_536;

    private readonly IReadOnlyList<ReadOnlyMemory<byte>> _chunks;

    internal ItemContent(IReadOnlyList<ReadOnlyMemory<byte>> chunks)
    {
        _chunks = chunks;
        Length = chunks.Sum(static chunk => (long)chunk.Length);
    }

    /// <summary>Gets an item with nothing in it.</summary>
    public static ItemContent Empty { get; } = new([]);

    /// <summary>Gets how many bytes there are.</summary>
    public long Length { get; }

    /// <summary>Gets the bytes, in order. There are no chunks when there are no bytes.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> Chunks => _chunks;

    /// <summary>Copies bytes into an item.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The content.</returns>
    public static ItemContent From(ReadOnlySpan<byte> bytes)
    {
        var builder = new ItemContentBuilder();
        builder.Append(bytes);

        return builder.Build();
    }

    /// <summary>Copies text into an item, as UTF-8.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static ItemContent FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return From(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Reads a stream to its end.</summary>
    /// <param name="source">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public static async ValueTask<ItemContent> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        var builder = new ItemContentBuilder();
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

    /// <summary>Writes every byte to a stream.</summary>
    /// <param name="destination">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the last byte is written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    public async ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        foreach (var chunk in _chunks)
        {
            await destination.WriteAsync(chunk, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Copies every byte to memory of the caller's.</summary>
    /// <param name="destination">Where they go.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is shorter than <see cref="Length"/>.</exception>
    public void CopyTo(Span<byte> destination)
    {
        if (destination.Length < Length)
        {
            throw new ArgumentException($"There are {Length} bytes and room for {destination.Length}.", nameof(destination));
        }

        foreach (var chunk in _chunks)
        {
            chunk.Span.CopyTo(destination);
            destination = destination[chunk.Length..];
        }
    }

    /// <summary>Reads the bytes as UTF-8.</summary>
    /// <returns>The text.</returns>
    public string GetText()
    {
        var decoder = Encoding.UTF8.GetDecoder();
        var text = new StringBuilder();
        var characters = ArrayPool<char>.Shared.Rent(Encoding.UTF8.GetMaxCharCount(ChunkSize));

        try
        {
            for (var i = 0; i < _chunks.Count; i++)
            {
                text.Append(characters, 0, decoder.GetChars(_chunks[i].Span, characters, flush: i == _chunks.Count - 1));
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(characters);
        }

        return text.ToString();
    }

    /// <summary>Returns how long it is.</summary>
    /// <returns><c>1024 byte(s)</c>.</returns>
    public override string ToString() => $"{Length} byte(s)";

    /// <summary>Gives part of the bytes, and copies them only when they lie across two chunks.</summary>
    internal ReadOnlyMemory<byte> Slice(long offset, int length)
    {
        var chunk = (int)(offset / ChunkSize);
        var at = (int)(offset % ChunkSize);

        if (length == 0)
        {
            return default;
        }

        if (at + length <= _chunks[chunk].Length)
        {
            return _chunks[chunk].Slice(at, length);
        }

        var joined = new byte[length];
        var first = _chunks[chunk][at..];

        first.CopyTo(joined);
        _chunks[chunk + 1][..(length - first.Length)].CopyTo(joined.AsMemory(first.Length));

        return joined;
    }
}
