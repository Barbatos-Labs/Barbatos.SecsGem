// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Messages;

/// <summary>A message at a port, as it was on the link.</summary>
/// <param name="frame">The frame it came in.</param>
/// <param name="arrival">What it can be answered through, for one that arrived and was not an answer itself.</param>
internal sealed class MessageValue(FrameSent frame, Arrival? arrival = null)
{
    public FrameSent Frame => frame;

    public Arrival? Arrival => arrival;

    /// <summary>Reads the body. The caller disposes it.</summary>
    /// <exception cref="SecsDecodeException">It is not SECS-II.</exception>
    public SecsItem? ReadBody() => Bodies.Read(frame);

    /// <inheritdoc/>
    public override string ToString() => frame.Name;
}

/// <summary>An item at a port, in the bytes that it has on a link.</summary>
internal sealed class ItemValue(byte[] bytes)
{
    /// <summary>Reads it. The caller disposes it.</summary>
    public SecsItem Read() => SecsItem.Decode(bytes);

    /// <inheritdoc/>
    public override string ToString()
    {
        using var item = Read();
        return Items.ToValue(item)?.ToString() ?? item.ToString();
    }
}

/// <summary>Finds the body in a frame.</summary>
internal static class Bodies
{
    private const int Start = FrameTap.LengthBytes + MessageHeader.Length;

    public static SecsItem? Read(FrameSent frame)
        => frame.Kind == FrameKind.Data && frame.Bytes.Length > Start ? SecsItem.Decode(frame.Bytes[Start..]) : null;
}
