// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>
/// A blocked send in progress: the S13F9s one open for send has begun to take.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Shared by both stores so the two cannot take blocks by different rules</strong> - the
/// arrangement stream 8's run has, for the same reason. What a store adds is only where the
/// finished data set goes.
/// </para>
/// <para>
/// <strong>The end is the open's <c>LENGTH</c>, counted in values</strong>, because S13F9 carries
/// no <c>BLKEND</c> and its receiver was told the length at S13F1 - see <see cref="DataSetBlock"/>.
/// A block that would carry the count past it is refused.
/// </para>
/// <para>
/// <strong>In order, and the first block sets the base, the format and the correlation
/// number.</strong> S21F11's two rules for S21F11's reason - a receiver that appends needs only
/// the order - and two more that the reading of a block makes: every block is a run of one item's
/// values, so a block of another format is not a run of it; and the run is one transfer, so a block
/// with another <c>DATAID</c> is a second sender appending to the same data set.
/// </para>
/// <para>
/// <strong>Nothing is decoded.</strong> A block arrives as the bytes that encoded it, and joining
/// two is adding their headers' lengths and putting the bytes behind the headers end to end - which
/// works for a list as for an array, a list's body being its elements' encodings one after another.
/// </para>
/// </remarks>
internal sealed class DataSetSendRun
{
    private readonly List<ReadOnlyMemory<byte>> _bodies = [];

    private DataSetSendRun(uint dataId, uint firstNumber, SecsFormat format)
    {
        DataId = dataId;
        Next = firstNumber;
        Format = format;
    }

    /// <summary>Gets the run's correlation number - the first block's <c>DATAID</c>.</summary>
    internal uint DataId { get; }

    /// <summary>Gets the format every block of the run carries - the first block's.</summary>
    internal SecsFormat Format { get; }

    /// <summary>Gets the number the next block must carry.</summary>
    /// <remarks>
    /// A <see cref="long"/>, for the lesson stream 8's run paid for: in <see cref="uint"/> the
    /// number after <see cref="uint.MaxValue"/> would wrap to nought and a host could carry on
    /// from there.
    /// </remarks>
    internal long Next { get; private set; }

    /// <summary>Gets how many values the run has taken.</summary>
    internal long Received { get; private set; }

    /// <summary>Gets what the joined item's header will state: elements for a list, bytes otherwise.</summary>
    internal long Length { get; private set; }

    /// <summary>Reads a block's header and finds the values behind it.</summary>
    /// <param name="data">The block, as the encoded item that carried it.</param>
    /// <param name="piece">Its format, its header's length, its value count and the bytes of its values.</param>
    /// <returns>Whether it was one well-formed item.</returns>
    internal static bool TryRead(DataSetPayload data, out Piece piece)
    {
        piece = default;

        var encoded = data.Encoded;

        if (!DataSetCodec.TryReadHeader(encoded.Span, out var format, out var length, out var headerSize)
            || DataSetCodec.Skip(encoded.Span, 0) != encoded.Length)
        {
            return false;
        }

        piece = new Piece(format, length, DataSetCodec.Values(format, length), encoded[headerSize..]);

        return true;
    }

    /// <summary>Decides whether a block is the next one of a run, or may begin one.</summary>
    /// <param name="run">The run in progress, or <see langword="null"/> when none has begun.</param>
    /// <param name="declaredLength">The <c>LENGTH</c> the open declared.</param>
    /// <param name="dataId">The block's <c>DATAID</c>.</param>
    /// <param name="blockNumber">The block's <c>BLKNUM</c>.</param>
    /// <param name="piece">The block, read.</param>
    /// <param name="admitted">The run the block belongs to - <paramref name="run"/>, or a new one it would begin.</param>
    /// <returns>Whether the block may be taken. Nothing is changed either way.</returns>
    /// <remarks>
    /// The header's own limit is checked beside the declared count, because a run of
    /// <c>U8</c>s can reach the three length bytes' sixteen megabytes long before its count
    /// reaches any <c>LENGTH</c> a host might declare - and a joined item whose header could not
    /// state its length is not an item.
    /// </remarks>
    internal static bool TryAdmit(
        DataSetSendRun? run,
        uint declaredLength,
        uint dataId,
        uint blockNumber,
        Piece piece,
        out DataSetSendRun admitted)
    {
        admitted = run ?? new DataSetSendRun(dataId, blockNumber, piece.Format);

        return admitted.DataId == dataId
            && blockNumber == admitted.Next
            && piece.Format == admitted.Format
            && admitted.Received + piece.Values <= declaredLength
            && admitted.Length + piece.Length <= DataSetCodec.MaximumLengthField;
    }

    /// <summary>Whether a block is the last one the declared length has room for.</summary>
    /// <param name="piece">The block, read.</param>
    /// <param name="declaredLength">The <c>LENGTH</c> the open declared.</param>
    /// <returns>Whether it brings the count to the declared length.</returns>
    internal bool Completes(Piece piece, uint declaredLength) => Received + piece.Values == declaredLength;

    /// <summary>Takes a block that is not the last.</summary>
    /// <param name="piece">The block, read. Its bytes are already the store's, copied out of the message.</param>
    internal void Take(Piece piece)
    {
        _bodies.Add(piece.Body);
        Received += piece.Values;
        Length += piece.Length;
        Next++;
    }

    /// <summary>The whole data set: a header, the blocks taken so far and the last one, without taking it.</summary>
    /// <param name="last">The block that completes the run.</param>
    /// <returns>The encoded item, in pieces, in order.</returns>
    /// <remarks>
    /// Without taking it, so a store whose write fails has changed nothing: the run still waits for
    /// that block, and a host told nothing can send it again.
    /// </remarks>
    internal IReadOnlyList<ReadOnlyMemory<byte>> With(Piece last)
        => [DataSetCodec.Header(Format, (int)(Length + last.Length)), .. _bodies, last.Body];

    /// <summary>How many values the whole data set carries once the last block is added.</summary>
    /// <param name="last">The block that completes the run.</param>
    /// <returns>The value count.</returns>
    internal int CountWith(Piece last) => (int)(Received + last.Values);

    /// <summary>Joins pieces into one array.</summary>
    /// <param name="pieces">The pieces, in order.</param>
    /// <returns>Their bytes, end to end.</returns>
    /// <remarks>
    /// For the in-memory store only, which holds every data set as one array and always has -
    /// S13F3's item is encoded into one. The file store never joins them: it writes the pieces to
    /// the record one after another, so a data set sent in blocks to keep each message off the
    /// large object heap is not put back on it by the store.
    /// </remarks>
    internal static byte[] Join(IReadOnlyList<ReadOnlyMemory<byte>> pieces)
    {
        var joined = new byte[pieces.Sum(piece => piece.Length)];
        var at = 0;

        foreach (var piece in pieces)
        {
            piece.Span.CopyTo(joined.AsSpan(at));
            at += piece.Length;
        }

        return joined;
    }

    /// <summary>A block, read: its format, its header's length, how many values that is, and the bytes of them.</summary>
    internal readonly record struct Piece(SecsFormat Format, int Length, long Values, ReadOnlyMemory<byte> Body);
}
