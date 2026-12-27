// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.Recipes;

/// <summary>What is in a recipe - <c>RCPBODY</c>: bytes or text.</summary>
/// <remarks>
/// <para>
/// A body goes as binary or as ASCII, and <see cref="IsText"/> says which, so that one that came as text goes
/// back as text. E5 allows a body of integers too; this library does not read one, and says so to its sender.
/// </para>
/// <para>
/// It owns its bytes: everything that makes one copies what it is given. They are kept in chunks, so that no
/// array of them reaches the large object heap.
/// </para>
/// </remarks>
public sealed class RecipeBody
{
    internal RecipeBody(ChunkedBytes bytes, bool isText)
    {
        Bytes = bytes;
        IsText = isText;
    }

    /// <summary>Gets a binary body with nothing in it.</summary>
    public static RecipeBody Empty { get; } = new(ChunkedBytes.Empty, isText: false);

    /// <summary>Gets whether it goes as ASCII and not as binary. Then each byte is one character.</summary>
    public bool IsText { get; }

    /// <summary>Gets how many bytes there are.</summary>
    public long Length => Bytes.Length;

    /// <summary>Gets the bytes, in order. There are no chunks when there are no bytes.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> Chunks => Bytes.Chunks;

    internal ChunkedBytes Bytes { get; }

    /// <summary>Copies bytes into a binary body.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The body.</returns>
    public static RecipeBody From(ReadOnlySpan<byte> bytes) => new(ChunkedBytes.From(bytes), isText: false);

    /// <summary>Copies text into a body that goes as ASCII.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A character is not one byte. Send such a text as bytes.</exception>
    public static RecipeBody FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.AsSpan().ContainsAnyExceptInRange('\0', '\u00FF'))
        {
            throw new ArgumentException("An item of text has one byte for each character, and this text has one that does not fit.", nameof(text));
        }

        return new RecipeBody(ChunkedBytes.From(Encoding.Latin1.GetBytes(text)), isText: true);
    }

    /// <summary>Reads a stream to its end into a binary body.</summary>
    /// <param name="source">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public static async ValueTask<RecipeBody> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new RecipeBody(await ChunkedBytes.ReadFromAsync(source, cancellationToken).ConfigureAwait(false), isText: false);
    }

    /// <summary>Writes every byte to a stream.</summary>
    /// <param name="destination">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the last byte is written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    public ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        return Bytes.WriteToAsync(destination, cancellationToken);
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

        Bytes.CopyTo(0, destination);
    }

    /// <summary>Reads the body as text: one character for each byte of a text body, and UTF-8 for a binary one.</summary>
    /// <returns>The text.</returns>
    public string GetText()
        => IsText
            ? string.Create((int)Length, Bytes, static (text, bytes) =>
            {
                foreach (var chunk in bytes.Chunks)
                {
                    Encoding.Latin1.GetChars(chunk.Span, text);
                    text = text[chunk.Length..];
                }
            })
            : Bytes.GetText();

    /// <summary>Returns how long it is and how it goes.</summary>
    /// <returns><c>1024 byte(s)</c>, or <c>1024 character(s)</c>.</returns>
    public override string ToString() => IsText ? $"{Length} character(s)" : $"{Length} byte(s)";
}
