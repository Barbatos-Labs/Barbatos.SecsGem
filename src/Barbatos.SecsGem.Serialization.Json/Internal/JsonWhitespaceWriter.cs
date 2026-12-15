// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;

namespace Barbatos.SecsGem.Serialization.Json.Internal;

/// <summary>
/// Hands what a <see cref="System.Text.Json.Utf8JsonWriter"/> writes on to another buffer writer,
/// with its newlines and its indentation replaced by the ones a <see cref="SecsWriteOptions"/>
/// asked for.
/// </summary>
/// <remarks>
/// <para>
/// <c>Utf8JsonWriter</c> on .NET 8 has no setting for either: it writes
/// <see cref="Environment.NewLine"/> and two spaces a level, so the same message written on Windows
/// and on Linux came out as two different documents - which is the one thing
/// <see cref="SecsWriteOptions.NewLine"/> says it exists to prevent, and which the other three
/// spokes have always honoured. .NET 9 added both settings, within limits: a newline of
/// <c>\n</c> or <c>\r\n</c> and an indent of at most 127. <see cref="JsonFormatWriter"/> uses them
/// wherever they reach and this type everywhere else, so every runtime writes the same bytes.
/// </para>
/// <para>
/// The rewrite is safe because of what JSON is. A raw CR or LF byte can only be whitespace between
/// tokens: inside a string the writer escapes both, and this package never writes a raw value. And
/// a run of spaces straight after a newline can only be indentation, two to a level, since the
/// writer puts one space after a colon and none anywhere else.
/// </para>
/// <para>
/// Two branches here are defensive, and the negative controls say so rather than a comment
/// pretending otherwise. The indentation count carries across <see cref="Advance"/> calls, although
/// <c>Utf8JsonWriter</c> reserves room for a newline, its indentation and the token after it before
/// writing any of them, so on today's runtimes the three always arrive together - that is the
/// writer's implementation and not its contract. And a CR is dropped, which only matters where the
/// writer's own newline is CRLF: .NET 8 on Windows. Deleting either leaves the suite green on Linux.
/// </para>
/// </remarks>
internal sealed class JsonWhitespaceWriter : IBufferWriter<byte>, IDisposable
{
    /// <summary>The indentation <c>Utf8JsonWriter</c> writes when nothing says otherwise.</summary>
    internal const int NativeIndentSize = 2;

    private const int MinimumBufferSize = 4096;

    private readonly IBufferWriter<byte> _inner;
    private readonly byte[] _newLine;
    private readonly int _indentSize;
    private byte[] _buffer;

    // Spaces seen since the last newline and not yet written; -1 outside an indentation run.
    private int _pendingSpaces = -1;

    /// <summary>Initializes a new instance of the <see cref="JsonWhitespaceWriter"/> class.</summary>
    /// <param name="inner">Where the rewritten bytes go.</param>
    /// <param name="newLine">The newline to write in place of the writer's own.</param>
    /// <param name="indentSize">The spaces per level to write in place of the writer's two; below zero is zero.</param>
    public JsonWhitespaceWriter(IBufferWriter<byte> inner, string newLine, int indentSize)
    {
        _inner = inner;
        _newLine = Encoding.UTF8.GetBytes(newLine);
        _indentSize = Math.Max(0, indentSize);
        _buffer = ArrayPool<byte>.Shared.Rent(MinimumBufferSize);
    }

    /// <summary>
    /// Whether <c>Utf8JsonWriter</c> can write these options itself on the running runtime, so no
    /// rewrite is needed.
    /// </summary>
    /// <param name="newLine">The newline asked for.</param>
    /// <param name="indentSize">The spaces per level asked for.</param>
    /// <returns><see langword="true"/> when the writer's own settings produce exactly these bytes.</returns>
    public static bool IsNative(string newLine, int indentSize)
    {
#if NET9_0_OR_GREATER
        return newLine is "\n" or "\r\n" && indentSize is >= 0 and <= 127;
#else
        return newLine == Environment.NewLine && indentSize == NativeIndentSize;
#endif
    }

    /// <inheritdoc/>
    public void Advance(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var source = _buffer.AsSpan(0, count);

        while (!source.IsEmpty)
        {
            if (_pendingSpaces >= 0)
            {
                // Inside the indentation after a newline: count it, and write it out rescaled at
                // the first byte that is not a space.
                var spaces = source.IndexOfAnyExcept((byte)' ');
                if (spaces < 0)
                {
                    _pendingSpaces += source.Length;
                    return;
                }

                _pendingSpaces += spaces;
                WriteSpaces(_pendingSpaces / NativeIndentSize * _indentSize);
                _pendingSpaces = -1;
                source = source[spaces..];
                continue;
            }

            var at = source.IndexOfAny((byte)'\r', (byte)'\n');
            if (at < 0)
            {
                Write(source);
                return;
            }

            Write(source[..at]);

            // The writer's newline is CRLF or LF depending on where it runs: drop the CR and turn
            // the LF into the newline that was asked for.
            if (source[at] == (byte)'\n')
            {
                Write(_newLine);
                _pendingSpaces = 0;
            }

            source = source[(at + 1)..];
        }
    }

    /// <inheritdoc/>
    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Reserve(sizeHint);
        return _buffer;
    }

    /// <inheritdoc/>
    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Reserve(sizeHint);
        return _buffer;
    }

    /// <summary>Returns the buffer to the pool.</summary>
    public void Dispose()
    {
        var buffer = _buffer;
        _buffer = [];

        if (buffer.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private void Reserve(int sizeHint)
    {
        ObjectDisposedException.ThrowIf(_buffer.Length == 0, this);

        if (sizeHint > _buffer.Length)
        {
            // Nothing in the old buffer is live: every byte handed out was taken by Advance.
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = ArrayPool<byte>.Shared.Rent(sizeHint);
        }
    }

    private void Write(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.IsEmpty)
        {
            bytes.CopyTo(_inner.GetSpan(bytes.Length));
            _inner.Advance(bytes.Length);
        }
    }

    private void WriteSpaces(int count)
    {
        if (count > 0)
        {
            _inner.GetSpan(count)[..count].Fill((byte)' ');
            _inner.Advance(count);
        }
    }
}
