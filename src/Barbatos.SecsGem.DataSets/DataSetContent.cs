// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Text;
using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.DataSets;

/// <summary>What is in a data set: a run of bytes, or records.</summary>
/// <remarks>
/// <para>
/// A data set is a file and can be a hundred megabytes. Its bytes are kept in chunks, so that no array of
/// them reaches the large object heap.
/// </para>
/// <para>
/// <strong>A record is one <c>FILDAT</c></strong>, and its boundaries are the only thing that content of
/// records has over a stream of the same bytes. A record of no bytes is a record.
/// </para>
/// <para>It owns its bytes: everything that makes one copies what it is given.</para>
/// </remarks>
public sealed class DataSetContent
{
    private readonly ChunkedBytes _bytes;

    /// <summary>Where each record ends, counted from the first byte. Null for a stream.</summary>
    private readonly IReadOnlyList<long>? _ends;

    internal DataSetContent(ChunkedBytes bytes, IReadOnlyList<long>? ends)
    {
        _bytes = bytes;
        _ends = ends;

        for (var i = 0; i < RecordCount; i++)
        {
            RecordLength = Math.Max(RecordLength, GetRecordLength(i));
        }
    }

    /// <summary>Gets a stream with nothing in it.</summary>
    public static DataSetContent Empty { get; } = new(ChunkedBytes.Empty, null);

    /// <summary>Gets whether it is divided into records - <c>RTYPE</c>.</summary>
    public DataSetRecordType RecordType => _ends is null ? DataSetRecordType.Stream : DataSetRecordType.Discrete;

    /// <summary>Gets how many bytes there are, in all records together.</summary>
    public long Length => _bytes.Length;

    /// <summary>Gets how many records there are. A stream has none.</summary>
    public int RecordCount => _ends?.Count ?? 0;

    /// <summary>Gets how many bytes the longest record has. A stream has none.</summary>
    public int RecordLength { get; }

    /// <summary>Gets the bytes, in order. A chunk ends where it is full and not where a record does.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> Chunks => _bytes.Chunks;

    /// <summary>Gets where a reader is that has read everything: a byte in a stream, or a record.</summary>
    internal long End => _ends?.Count ?? _bytes.Length;

    internal ChunkedBytes Bytes => _bytes;

    /// <summary>Copies bytes into a stream.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The content.</returns>
    public static DataSetContent From(ReadOnlySpan<byte> bytes) => new(ChunkedBytes.From(bytes), null);

    /// <summary>Copies text into a stream, as UTF-8.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static DataSetContent FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return From(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Copies records.</summary>
    /// <param name="records">The records, in order.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="records"/> is <see langword="null"/>.</exception>
    public static DataSetContent FromRecords(IEnumerable<ReadOnlyMemory<byte>> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        var builder = new DataSetContentBuilder();

        foreach (var record in records)
        {
            builder.Append(record.Span);
        }

        return builder.Build(DataSetRecordType.Discrete);
    }

    /// <summary>Copies records of text, as UTF-8: the lines of a log, for one.</summary>
    /// <param name="records">The records, in order. Nothing is put between them.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="records"/> or one of the records is <see langword="null"/>.</exception>
    public static DataSetContent FromRecords(IEnumerable<string> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        return FromRecords(records.Select(static record => new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(record))));
    }

    /// <summary>Reads a stream to its end.</summary>
    /// <param name="source">The stream. It is left open.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The content, which is not divided into records.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public static async ValueTask<DataSetContent> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new DataSetContent(await ChunkedBytes.ReadFromAsync(source, cancellationToken).ConfigureAwait(false), null);
    }

    /// <summary>Writes every byte to a stream, with nothing between the records.</summary>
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
        RequireRoom(Length, destination);
        _bytes.CopyTo(0, destination);
    }

    /// <summary>Reads the bytes as UTF-8, with nothing between the records.</summary>
    /// <returns>The text.</returns>
    public string GetText() => _bytes.GetText();

    /// <summary>Gives the length of one record.</summary>
    /// <param name="index">Which, from nought.</param>
    /// <returns>How many bytes it has.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such record. A stream has none.</exception>
    public int GetRecordLength(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, RecordCount);

        return (int)(_ends![index] - Start(index));
    }

    /// <summary>Copies one record to memory of the caller's.</summary>
    /// <param name="index">Which, from nought.</param>
    /// <param name="destination">Where it goes.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is shorter than the record.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such record. A stream has none.</exception>
    public void CopyRecordTo(int index, Span<byte> destination)
    {
        var length = GetRecordLength(index);

        RequireRoom(length, destination);
        _bytes.CopyTo(Start(index), destination[..length]);
    }

    /// <summary>Reads one record as UTF-8.</summary>
    /// <param name="index">Which, from nought.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such record. A stream has none.</exception>
    public string GetRecordText(int index)
    {
        var length = GetRecordLength(index);
        var rented = ArrayPool<byte>.Shared.Rent(length);

        try
        {
            _bytes.CopyTo(Start(index), rented.AsSpan(0, length));

            return Encoding.UTF8.GetString(rented, 0, length);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>Returns how long it is.</summary>
    /// <returns><c>1024 byte(s)</c>, or <c>1024 byte(s) in 16 record(s)</c>.</returns>
    public override string ToString()
        => RecordType is DataSetRecordType.Stream ? $"{Length} byte(s)" : $"{Length} byte(s) in {RecordCount} record(s)";

    /// <summary>Gives where a record begins, which is where the one before it ends.</summary>
    internal long Start(int index) => index == 0 ? 0 : _ends![index - 1];

    private static void RequireRoom(long length, Span<byte> destination)
    {
        if (destination.Length < length)
        {
            throw new ArgumentException($"There are {length} bytes and room for {destination.Length}.", nameof(destination));
        }
    }
}
