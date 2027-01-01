// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>Writes each frame of a link into the trace, and finds what it answers.</summary>
/// <param name="link">The link.</param>
/// <param name="setup">The trace and the clock of the run.</param>
/// <param name="sent">Told of each frame before it can arrive.</param>
internal sealed class FrameTap(Link link, RunSetup setup, Action<FrameSent> sent)
{
    /// <summary>How many bytes there are before the header: the length of what follows.</summary>
    public const int LengthBytes = 4;

    // Longer than anybody waits, so that a fast clock is careful until the one who asked has given up.
    private static readonly TimeSpan Longer = TimeSpan.FromSeconds(1);

    private readonly Dictionary<(EndpointRole By, int SystemBytes, bool IsControl), Asked> _open = [];

    /// <summary>Gets the messages of both ends, in the order in which they were sent.</summary>
    public FrameHistory Messages { get; } = new(setup.Clock);

    /// <summary>Gets how many connections there have been.</summary>
    public int Connection { get; private set; }

    public static MessageHeader HeaderOf(FrameSent frame) => MessageHeader.Parse(frame.Bytes.Span[LengthBytes..]);

    public void BeginConnection()
    {
        // In the trace's own order, as everything here is: a frame of the last connection may be on its way in.
        Connection++;

        lock (_open)
        {
            foreach (var asked in _open.Values)
            {
                asked.Care?.Dispose();
            }

            _open.Clear();
        }
    }

    public FrameSent Add(EndpointRole from, int connection, byte[] bytes)
    {
        var header = MessageHeader.Parse(bytes.AsSpan(LengthBytes));
        var kind = KindOf(header);
        var to = from == EndpointRole.Host ? EndpointRole.Equipment : EndpointRole.Host;
        var asking = Exchange.Current;

        return setup.Trace.Add(stamp =>
        {
            lock (_open)
            {
                var answered = Answered(from, kind, header, bytes);
                answered?.Care?.Dispose();

                var frame = new FrameSent(
                    stamp,
                    link.Id,
                    connection,
                    from,
                    kind,
                    header.IsDataMessage ? header.Stream : (byte)0,
                    header.IsDataMessage ? header.Function : (byte)0,
                    header is { IsDataMessage: true, ReplyExpected: true },
                    answered?.Frame.Sequence,
                    bytes);

                if (kind == FrameKind.Data)
                {
                    if (header.ReplyExpected)
                    {
                        Ask((to, header.SystemBytes, false), frame, asking, link.Timers.T3);
                    }

                    if (header.IsPrimary)
                    {
                        asking?.AddSent(frame);
                    }

                    answered?.Exchange?.AddAnswer(frame);
                    Messages.Add(frame);
                }
                else if (kind is FrameKind.SelectRequest or FrameKind.DeselectRequest or FrameKind.LinktestRequest)
                {
                    Ask((to, header.SystemBytes, true), frame, asking, link.Timers.T6);
                }

                sent(frame);
                return frame;
            }
        }, link.Equipment.Endpoint);
    }

    /// <summary>Writes down that something was made to go wrong.</summary>
    /// <param name="from">Who sent the message, if it is about one.</param>
    /// <param name="fault">What went wrong.</param>
    /// <param name="bytes">The message, as it should have been.</param>
    public void Note(EndpointRole? from, FaultKind fault, byte[]? bytes)
    {
        var header = bytes is null ? default : MessageHeader.Parse(bytes.AsSpan(LengthBytes));
        setup.Trace.Add(stamp => new FaultHappened(stamp, link.Id, from, fault, header.Stream, header.Function), link.Equipment.Endpoint);
    }

    /// <summary>Keeps a question until its answer comes, or until nobody waits for one any more.</summary>
    private void Ask((EndpointRole By, int SystemBytes, bool IsControl) key, FrameSent frame, Exchange? exchange, TimeSpan limit)
    {
        if (_open.Remove(key, out var before))
        {
            before.Care?.Dispose();
        }

        _open[key] = new Asked(frame, exchange, setup.Pace?.Careful(limit + Longer));
    }

    private static FrameKind KindOf(MessageHeader header) => header.MessageType switch
    {
        MessageType.DataMessage => header.IsDataMessage ? FrameKind.Data : FrameKind.Unknown,
        MessageType.SelectRequest => FrameKind.SelectRequest,
        MessageType.SelectResponse => FrameKind.SelectResponse,
        MessageType.DeselectRequest => FrameKind.DeselectRequest,
        MessageType.DeselectResponse => FrameKind.DeselectResponse,
        MessageType.LinkTestRequest => FrameKind.LinktestRequest,
        MessageType.LinkTestResponse => FrameKind.LinktestResponse,
        MessageType.RejectRequest => FrameKind.Reject,
        MessageType.SeparateRequest => FrameKind.Separate,
        _ => FrameKind.Unknown,
    };

    /// <summary>Finds what a frame answers. A report of stream 9 names it in its body.</summary>
    private Asked? Answered(EndpointRole from, FrameKind kind, MessageHeader header, byte[] bytes)
    {
        (EndpointRole, int, bool)? key = kind switch
        {
            FrameKind.Data when !header.IsPrimary => (from, header.SystemBytes, false),
            FrameKind.Data when header.Stream == 9 && header.Function is 1 or 3 or 5 or 7 or 11 && bytes.Length >= LengthBytes + (2 * MessageHeader.Length)
                => (from, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(bytes.Length - sizeof(int))), false),
            FrameKind.SelectResponse or FrameKind.DeselectResponse or FrameKind.LinktestResponse or FrameKind.Reject => (from, header.SystemBytes, true),
            _ => null,
        };

        return key is { } asked && _open.Remove(asked, out var open) ? open : null;
    }

    /// <summary>A question that has no answer yet.</summary>
    /// <param name="Frame">It.</param>
    /// <param name="Exchange">What the node that asks it wants to know afterwards.</param>
    /// <param name="Care">Keeps a fast clock from running away meanwhile.</param>
    private sealed record Asked(FrameSent Frame, Exchange? Exchange, IDisposable? Care);
}
