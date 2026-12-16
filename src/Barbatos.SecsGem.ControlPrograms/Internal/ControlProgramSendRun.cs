// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>
/// A blocked send in progress: the S8F7s one grant has begun to take.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Shared by both stores so the two cannot take blocks by different rules</strong> - the
/// arrangement <see cref="ControlProgramCodec.TrySlice"/> already has for cutting them. What a store
/// adds is only where the finished program goes.
/// </para>
/// <para>
/// <strong>The end is the grant's <c>LENGTH</c></strong>, because S8F7 carries no <c>BLKEND</c>
/// and needs none: the host declared how long the program is before the first block, so the block
/// that brings what has arrived to that length is the last one. A block that would carry the total
/// past it is refused.
/// </para>
/// <para>
/// <strong>In order, and the first block sets the base</strong> - S21F11's two rules, for S21F11's
/// reason: a receiver that appends needs only the order, and no row carries an offset. Where
/// counting starts mattered at S8F9 because there the host names a block the machine must find;
/// here the machine finds nothing, so the base is whatever the host's first block says.
/// </para>
/// <para>
/// <strong>One program per run, named by the first block.</strong> The grant is stream 8's single
/// anonymous one, so a block naming another program while a run is open is a second transfer on
/// one grant and is refused.
/// </para>
/// </remarks>
internal sealed class ControlProgramSendRun
{
    private readonly List<ReadOnlyMemory<byte>> _blocks = [];

    private ControlProgramSendRun(string controlProgramId, uint firstNumber)
    {
        Id = controlProgramId;
        Next = firstNumber;
    }

    /// <summary>Gets the program the run is filling - the first block's <c>CPID</c>.</summary>
    internal string Id { get; }

    /// <summary>Gets the number the next block must carry.</summary>
    /// <remarks>
    /// A <see cref="long"/> on purpose, the lesson <see cref="ControlProgramCodec.TrySlice"/> paid
    /// for: in <see cref="uint"/> the number after <see cref="uint.MaxValue"/> would wrap to nought
    /// and a host could carry on from there.
    /// </remarks>
    internal long Next { get; private set; }

    /// <summary>Gets how many bytes the run has taken.</summary>
    internal long Received { get; private set; }

    /// <summary>Gets the blocks taken so far, in order.</summary>
    internal IReadOnlyList<ReadOnlyMemory<byte>> Blocks => _blocks;

    /// <summary>Decides whether a block is the next one of a run, or may begin one.</summary>
    /// <param name="run">The run in progress, or <see langword="null"/> when none has begun.</param>
    /// <param name="grantedLength">The <c>LENGTH</c> the grant was given for.</param>
    /// <param name="controlProgramId">The block's <c>CPID</c>.</param>
    /// <param name="blockNumber">The block's <c>BLKNUM</c>.</param>
    /// <param name="length">How many bytes the block carries.</param>
    /// <param name="admitted">The run the block belongs to - <paramref name="run"/>, or a new one it would begin.</param>
    /// <returns>Whether the block may be taken. Nothing is changed either way.</returns>
    internal static bool TryAdmit(
        ControlProgramSendRun? run,
        uint grantedLength,
        string controlProgramId,
        uint blockNumber,
        int length,
        out ControlProgramSendRun admitted)
    {
        admitted = run ?? new ControlProgramSendRun(controlProgramId, blockNumber);

        return string.Equals(admitted.Id, controlProgramId, StringComparison.Ordinal)
            && blockNumber == admitted.Next
            && admitted.Received + length <= grantedLength;
    }

    /// <summary>Whether a block of this length is the last one the grant has room for.</summary>
    /// <param name="length">How many bytes it carries.</param>
    /// <param name="grantedLength">The <c>LENGTH</c> the grant was given for.</param>
    /// <returns>Whether it brings the total to the granted length.</returns>
    internal bool Completes(int length, uint grantedLength) => Received + length == grantedLength;

    /// <summary>Takes a block that is not the last.</summary>
    /// <param name="block">Its bytes, already copied out of the message.</param>
    internal void Take(ReadOnlyMemory<byte> block)
    {
        _blocks.Add(block);
        Received += block.Length;
        Next++;
    }

    /// <summary>The whole program: the blocks taken so far and the last one, without taking it.</summary>
    /// <param name="last">The block that completes the run.</param>
    /// <returns>The blocks in order.</returns>
    /// <remarks>
    /// Without taking it, so a store whose write fails has changed nothing: the run still waits for
    /// that block, and a host told nothing can send it again.
    /// </remarks>
    internal IReadOnlyList<ReadOnlyMemory<byte>> With(ReadOnlyMemory<byte> last) => [.. _blocks, last];

    /// <summary>Joins blocks into one array.</summary>
    /// <param name="blocks">The blocks, in order.</param>
    /// <returns>Their bytes, end to end.</returns>
    /// <remarks>
    /// For the in-memory store only, which holds every program as one array and always has - S8F3's
    /// body is copied out of its message whole. The file store never joins them: it writes the
    /// blocks to the record one after another, so a program sent in blocks to keep each message off
    /// the large object heap is not put back on it by the store.
    /// </remarks>
    internal static byte[] Join(IReadOnlyList<ReadOnlyMemory<byte>> blocks)
    {
        var joined = new byte[blocks.Sum(block => block.Length)];
        var at = 0;

        foreach (var block in blocks)
        {
            block.Span.CopyTo(joined.AsSpan(at));
            at += block.Length;
        }

        return joined;
    }
}
