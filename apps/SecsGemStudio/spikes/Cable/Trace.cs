// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Serialization.Sml;

namespace Barbatos.SecsGemStudio.Spikes.Cable;

/// <summary>Which node of the graph is running on this flow of control.</summary>
internal static class RunningNode
{
    private static readonly AsyncLocal<string?> Flow = new();

    // The wrong way to do it, kept to show that the check notices.
    private static volatile string? _shared;

    /// <summary>Gets or sets a value indicating whether the node is read from the shared field instead.</summary>
    public static bool UseSharedField { get; set; }

    /// <summary>Gets the node, or <see langword="null"/> for what the connection does on its own.</summary>
    public static string? Current => UseSharedField ? _shared : Flow.Value;

    /// <summary>Runs one node.</summary>
    public static async Task RunAsync(string node, Func<Task> body)
    {
        Flow.Value = node;
        _shared = node;
        await body().ConfigureAwait(false);
    }
}

/// <summary>One frame as it went onto the cable.</summary>
/// <param name="sequence">Its place in the trace.</param>
/// <param name="at">When, on the simulated clock.</param>
/// <param name="link">The cable, and which time it was plugged in.</param>
/// <param name="fromHost">Which way it went.</param>
/// <param name="node">The node that sent it, if one did.</param>
/// <param name="bytes">The whole frame with its length prefix. Not a message: that goes back to the pool.</param>
/// <remarks>
/// A class and not a record: <see cref="MessageHeader"/> is an inline array, and the runtime refuses to
/// compare or to hash one.
/// </remarks>
internal sealed class TracedFrame(long sequence, TimeSpan at, string link, bool fromHost, string? node, byte[] bytes)
{
    public long Sequence => sequence;

    public TimeSpan At => at;

    public string Link => link;

    public bool FromHost => fromHost;

    public string? Node => node;

    public byte[] Bytes => bytes;

    /// <summary>Gets the header.</summary>
    public MessageHeader Header { get; } = MessageHeader.Parse(bytes.AsSpan(4));

    /// <summary>Gets a value indicating whether it carries data rather than the link's own business.</summary>
    public bool IsData => Header.MessageType == MessageType.DataMessage;

    /// <summary>Gets a value indicating whether it opens a transaction.</summary>
    public bool IsPrimary => IsData && Header.Function % 2 == 1;

    /// <summary>Gets a short name.</summary>
    public string Name => IsData ? $"S{Header.Stream}F{Header.Function}" : Header.MessageType.ToString();

    /// <summary>Builds the body, when somebody looks.</summary>
    public string Sml()
    {
        if (Bytes.Length <= 4 + MessageHeader.Length)
        {
            return string.Empty;
        }

        using var item = SecsItem.Decode(Bytes.AsMemory(4 + MessageHeader.Length));
        return item.ToSml();
    }
}

/// <summary>Everything that went over every cable, in one order.</summary>
internal sealed class Trace(ScaledClock clock)
{
    private readonly object _gate = new();
    private readonly List<TracedFrame> _frames = [];

    /// <summary>Gets how many flushes held something other than exactly one frame.</summary>
    public int OddFlushes { get; private set; }

    /// <summary>Records what one flush put on the cable.</summary>
    public void Add(string link, bool fromHost, string? node, ReadOnlySpan<byte> flushed)
    {
        lock (_gate)
        {
            if (flushed.Length < 4 || BinaryPrimitives.ReadInt32BigEndian(flushed) != flushed.Length - 4)
            {
                OddFlushes++;
                return;
            }

            _frames.Add(new TracedFrame(_frames.Count + 1, clock.Elapsed, link, fromHost, node, flushed.ToArray()));
        }
    }

    /// <summary>Copies what there is so far.</summary>
    public IReadOnlyList<TracedFrame> Snapshot()
    {
        lock (_gate)
        {
            return [.. _frames];
        }
    }

    /// <summary>Finds the primary a reply answers: the other way, on the same link, with its system bytes.</summary>
    public static TracedFrame? PrimaryOf(TracedFrame reply, IReadOnlyList<TracedFrame> frames)
        => frames.LastOrDefault(frame =>
            frame.Sequence < reply.Sequence
            && frame.IsPrimary
            && frame.Link == reply.Link
            && frame.FromHost != reply.FromHost
            && frame.Header.SystemBytes == reply.Header.SystemBytes);
}
