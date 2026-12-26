// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGem.Internal;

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
    public const int ChunkSize = ChunkedBytes.ChunkSize;

    private readonly ChunkedBytes _bytes;

    internal ItemContent(ChunkedBytes bytes) => _bytes = bytes;

    /// <summary>Gets an item with nothing in it.</summary>
    public static ItemContent Empty { get; } = new(ChunkedBytes.Empty);

    /// <summary>Gets how many bytes there are.</summary>
    public long Length => _bytes.Length;

    /// <summary>Gets the bytes, in order. There are no chunks when there are no bytes.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> Chunks => _bytes.Chunks;

    /// <summary>Copies bytes into an item.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The content.</returns>
    public static ItemContent From(ReadOnlySpan<byte> bytes) => new(ChunkedBytes.From(bytes));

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

        return new ItemContent(await ChunkedBytes.ReadFromAsync(source, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Writes every byte to a stream.</summary>
    /// <param name="destination">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the last byte is written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    public ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        return _bytes.WriteToAsync(destination, cancellationToken);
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

        _bytes.CopyTo(0, destination);
    }

    /// <summary>Reads the bytes as UTF-8.</summary>
    /// <returns>The text.</returns>
    public string GetText() => _bytes.GetText();

    /// <summary>Returns how long it is.</summary>
    /// <returns><c>1024 byte(s)</c>.</returns>
    public override string ToString() => $"{Length} byte(s)";

    /// <summary>Gives part of the bytes, and copies them only when they lie across two chunks.</summary>
    internal ReadOnlyMemory<byte> Slice(long offset, int length) => _bytes.Slice(offset, length);
}
