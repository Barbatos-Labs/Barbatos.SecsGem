// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using System.Text;
using CommunityToolkit.HighPerformance.Buffers;

namespace Barbatos.SecsGem.DataSets;

/// <summary>Reads and writes the fields of S13F1 to F10, and of S7F37 to F44.</summary>
internal static class DataSetCodec
{
    // ------------------------------------------------------------------ writing

    internal static SecsItem Name(string name) => SecsItem.A(name).Named("DSNAME");

    internal static SecsItem Acknowledgement(DataSetAcknowledgement code) => SecsItem.B((byte)code).Named("ACKC13");

    internal static SecsItem Acknowledgement(LargeProcessProgramAcknowledgement code) => SecsItem.B((byte)code).Named("ACKC7");

    internal static SecsItem Checkpoint(uint checkpoint) => SecsItem.U4(checkpoint).Named("CKPNT");

    internal static SecsItem Handle(uint handle) => SecsItem.U4(handle).Named("HANDLE");

    internal static SecsItem ReadLength(uint length) => SecsItem.U4(length).Named("READLN");

    /// <summary>Writes back a handle as it came, and an empty one for a handle that could not be read.</summary>
    /// <remarks>In its own format, for an end that compares items and not numbers.</remarks>
    internal static SecsItem Echo(SecsItem? handle)
        => (handle is null || ReadNumber(handle) is not { } number
            ? SecsItem.U4()
            : handle.Format switch
            {
                SecsFormat.U1 => SecsItem.U1((byte)number),
                SecsFormat.U2 => SecsItem.U2((ushort)number),
                SecsFormat.U8 => SecsItem.U8((ulong)number),
                SecsFormat.I1 => SecsItem.I1((sbyte)number),
                SecsFormat.I2 => SecsItem.I2((short)number),
                SecsFormat.I4 => SecsItem.I4((int)number),
                SecsFormat.I8 => SecsItem.I8((long)number),
                _ => SecsItem.U4((uint)number),
            }).Named("HANDLE");

    /// <summary>Writes part of a data set as one <c>FILDAT</c>.</summary>
    /// <remarks>
    /// The item only reads what it is given and does not own it, so nothing is copied unless the part lies across
    /// two chunks. Then it is copied to memory the message gives back.
    /// </remarks>
    internal static SecsItem Data(DataSetContent content, long offset, int length)
    {
        if (content.Bytes.TryGetSlice(offset, length, out var bytes))
        {
            return SecsItem.B(MemoryMarshal.AsMemory(bytes)).Named("FILDAT");
        }

        var joined = MemoryOwner<byte>.Allocate(length);
        content.Bytes.CopyTo(offset, joined.Span);

        return SecsItem.B(joined).Named("FILDAT");
    }

    // ------------------------------------------------------------------ reading

    internal static bool TryReadText(SecsItem? item, out string text)
    {
        text = item is not null && item.Format.IsText() ? item.GetString() : string.Empty;

        return item is not null && item.Format.IsText();
    }

    /// <summary>Reads a data set's name, in the list E5 has it in or by itself.</summary>
    /// <remarks>Older editions of E5 printed S13F1 without the list, and there are machines that send it so.</remarks>
    internal static bool TryReadName(SecsItem? body, out string name)
        => TryReadText(body is { IsList: true, Count: 1 } ? body[0] : body, out name);

    /// <summary>Reads a code as the byte it is, whether or not there is a name for it.</summary>
    internal static byte? ReadCode(SecsItem? item)
        => item is { Format: SecsFormat.Binary or SecsFormat.U1, Count: 1 } ? item.FirstValueOrDefault<byte>() : null;

    /// <summary>Reads a number that is only compared. One that no <see cref="uint"/> holds is the largest that it does.</summary>
    internal static uint? ReadLength(SecsItem item)
        => ReadNumber(item) is >= 0 and { } number ? (uint)Math.Min(number, uint.MaxValue) : null;

    /// <summary>Reads a number that names a place, as itself or not at all.</summary>
    internal static uint? ReadCheckpoint(SecsItem item)
        => ReadNumber(item) is >= 0 and <= uint.MaxValue and { } number ? (uint)number : null;

    /// <summary>Reads any whole number, which is what <c>HANDLE</c> can be.</summary>
    internal static decimal? ReadNumber(SecsItem item)
        => item.Count != 1
            ? null
            : item.Format switch
            {
                SecsFormat.U1 => item.FirstValueOrDefault<byte>(),
                SecsFormat.U2 => item.FirstValueOrDefault<ushort>(),
                SecsFormat.U4 => item.FirstValueOrDefault<uint>(),
                SecsFormat.U8 => item.FirstValueOrDefault<ulong>(),
                SecsFormat.I1 => item.FirstValueOrDefault<sbyte>(),
                SecsFormat.I2 => item.FirstValueOrDefault<short>(),
                SecsFormat.I4 => item.FirstValueOrDefault<int>(),
                SecsFormat.I8 => item.FirstValueOrDefault<long>(),
                _ => null,
            };

    /// <summary>Copies one <c>FILDAT</c> out of its message: bytes, or text with one character to a byte.</summary>
    /// <returns>False when it is something else. A character that is not one byte has lost the bytes it was.</returns>
    internal static bool TryAppend(SecsItem item, DataSetContentBuilder content)
    {
        if (item.Format is SecsFormat.Binary)
        {
            content.Append(item.Count == 0 ? default : item.GetMemory<byte>().Span);

            return true;
        }

        if (item.Format is not SecsFormat.ASCII)
        {
            return false;
        }

        var text = item.GetString();

        if (text.AsSpan().ContainsAnyExceptInRange('\0', '\u00FF'))
        {
            return false;
        }

        using var bytes = SpanOwner<byte>.Allocate(text.Length);
        Encoding.Latin1.GetBytes(text, bytes.Span);
        content.Append(bytes.Span);

        return true;
    }
}
