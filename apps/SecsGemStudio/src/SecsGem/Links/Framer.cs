// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using Barbatos.SecsGem;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>Finds the frames in what arrives from outside, in whatever pieces it comes.</summary>
/// <param name="longest">The longest that the library takes. What says that it is longer is no HSMS.</param>
/// <param name="found">Told of each, when its last byte is there.</param>
internal sealed class Framer(int longest, Action<byte[]> found)
{
    private readonly byte[] _length = new byte[FrameTap.LengthBytes];
    private byte[]? _frame;
    private int _count;
    private bool _isLost;

    /// <summary>Takes what comes next.</summary>
    /// <remarks>
    /// Once a length is wrong nobody knows where the next frame begins. The library ends the connection over it,
    /// so there is no more to find.
    /// </remarks>
    public void Take(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty && !_isLost)
        {
            var into = _frame ?? _length;
            var part = bytes[..Math.Min(bytes.Length, into.Length - _count)];
            part.CopyTo(into.AsSpan(_count));
            bytes = bytes[part.Length..];
            _count += part.Length;

            if (_count < into.Length)
            {
                return;
            }

            if (_frame is not null)
            {
                found(_frame);
                (_frame, _count) = (null, 0);
            }
            else if (BinaryPrimitives.ReadUInt32BigEndian(_length) is var length && length >= MessageHeader.Length && length <= longest)
            {
                _frame = new byte[FrameTap.LengthBytes + length];
                _length.CopyTo(_frame, 0);
            }
            else
            {
                _isLost = true;
            }
        }
    }
}
