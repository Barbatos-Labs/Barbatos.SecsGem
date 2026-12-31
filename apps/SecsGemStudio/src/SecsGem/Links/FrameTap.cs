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
/// <param name="trace">The trace.</param>
/// <param name="clock">The clock of the run.</param>
/// <param name="sent">Told of each frame before it can arrive.</param>
internal sealed class FrameTap(Id<Link> link, ITraceSink trace, TimeProvider clock, Action<FrameSent> sent)
{
    /// <summary>How many bytes there are before the header: the length of what follows.</summary>
    public const int LengthBytes = 4;

    private readonly Dictionary<(EndpointRole By, int SystemBytes, bool IsControl), (FrameSent Frame, Exchange? Exchange)> _open = [];

    /// <summary>Gets the messages of both ends, in the order in which they were sent.</summary>
    public FrameHistory Messages { get; } = new(clock);

    /// <summary>Gets how many connections there have been.</summary>
    public int Connection { get; private set; }

    public static MessageHeader HeaderOf(FrameSent frame) => MessageHeader.Parse(frame.Bytes.Span[LengthBytes..]);

    public void BeginConnection()
    {
        // In the trace's own order, as everything here is: a frame of the last connection may be on its way in.
        Connection++;

        lock (_open)
        {
            _open.Clear();
        }
    }

    public FrameSent Add(EndpointRole from, int connection, byte[] bytes)
    {
        var header = MessageHeader.Parse(bytes.AsSpan(LengthBytes));
        var kind = KindOf(header);
        var to = from == EndpointRole.Host ? EndpointRole.Equipment : EndpointRole.Host;
        var asking = Exchange.Current;

        return trace.Add(stamp =>
        {
            lock (_open)
            {
                var answered = Answered(from, kind, header, bytes);

                var frame = new FrameSent(
                    stamp,
                    link,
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
                        _open[(to, header.SystemBytes, false)] = (frame, asking);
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
                    _open[(to, header.SystemBytes, true)] = (frame, asking);
                }

                sent(frame);
                return frame;
            }
        });
    }

    /// <summary>Writes down that something was made to go wrong.</summary>
    /// <param name="from">Who sent the message, if it is about one.</param>
    /// <param name="fault">What went wrong.</param>
    /// <param name="bytes">The message, as it should have been.</param>
    public void Note(EndpointRole? from, FaultKind fault, byte[]? bytes)
    {
        var header = bytes is null ? default : MessageHeader.Parse(bytes.AsSpan(LengthBytes));
        trace.Add(stamp => new FaultHappened(stamp, link, from, fault, header.Stream, header.Function));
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
    private (FrameSent Frame, Exchange? Exchange)? Answered(EndpointRole from, FrameKind kind, MessageHeader header, byte[] bytes)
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
}
