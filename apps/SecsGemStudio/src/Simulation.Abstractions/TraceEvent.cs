// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A node, and the scenario it is in.</summary>
/// <param name="Scenario">The scenario.</param>
/// <param name="Node">The node.</param>
public readonly record struct NodeRef(Id<Scenario> Scenario, Id<Node> Node)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Scenario}/{Node}";
}

/// <summary>What every event of a trace has.</summary>
/// <param name="Sequence">Its place in the trace, from one.</param>
/// <param name="At">When, on the simulated clock, since the run began.</param>
/// <param name="Node">The node that was running where it came from, or nothing for what the link does by itself.</param>
public readonly record struct TraceStamp(long Sequence, TimeSpan At, NodeRef? Node)
{
    /// <summary>Gets the lot that it has to do with, or nothing.</summary>
    public string? Lot { get; init; }

    /// <summary>Gets the machine that had the lot, or that was made ready for its first one.</summary>
    public Id<Endpoint>? Machine { get; init; }
}

/// <summary>Something that happened in a run.</summary>
/// <remarks>It has codes and numbers and no sentence, so a trace can be read in another language later.</remarks>
/// <param name="Stamp">Where and when.</param>
public abstract record TraceEvent(TraceStamp Stamp)
{
    /// <summary>Gets its place in the trace, from one.</summary>
    public long Sequence => Stamp.Sequence;

    /// <summary>Gets when it was.</summary>
    public TimeSpan At => Stamp.At;

    /// <summary>Gets the node that it came from.</summary>
    public NodeRef? Node => Stamp.Node;

    /// <summary>Gets the lot that it has to do with, or nothing.</summary>
    public string? Lot => Stamp.Lot;
}

/// <summary>A node began.</summary>
public sealed record NodeStarted(TraceStamp Stamp) : TraceEvent(Stamp);

/// <summary>A node waits for somebody else, or for the time to pass.</summary>
/// <param name="Stamp">Where and when.</param>
/// <param name="Until">When it gives up, or nothing if it is not the node that decides that.</param>
public sealed record NodeWaiting(TraceStamp Stamp, TimeSpan? Until) : TraceEvent(Stamp);

/// <summary>A node is done.</summary>
/// <param name="Stamp">Where and when.</param>
/// <param name="Port">The port it went on at. A fork goes on at all of its ports and has none here, nor has an end.</param>
public sealed record NodeFinished(TraceStamp Stamp, string? Port) : TraceEvent(Stamp);

/// <summary>A line that somebody wants to read later.</summary>
public sealed record LogWritten(TraceStamp Stamp, string Text) : TraceEvent(Stamp);

/// <summary>Somebody did something in the run that is no step of the scenario.</summary>
/// <param name="Stamp">Where and when. It has no node.</param>
/// <param name="Deed">What it was, written as a node is.</param>
public sealed record DoneByHand(TraceStamp Stamp, Node Deed) : TraceEvent(Stamp);

/// <summary>Something that is not as it should be, and does not end the run.</summary>
public sealed record IssueNoted(TraceStamp Stamp, Issue Issue) : TraceEvent(Stamp);

/// <summary>What an HSMS frame is for.</summary>
public enum FrameKind
{
    /// <summary>A message of SECS-II.</summary>
    Data,

    /// <summary>Select.req.</summary>
    SelectRequest,

    /// <summary>Select.rsp.</summary>
    SelectResponse,

    /// <summary>Deselect.req.</summary>
    DeselectRequest,

    /// <summary>Deselect.rsp.</summary>
    DeselectResponse,

    /// <summary>Linktest.req.</summary>
    LinktestRequest,

    /// <summary>Linktest.rsp.</summary>
    LinktestResponse,

    /// <summary>Reject.req.</summary>
    Reject,

    /// <summary>Separate.req.</summary>
    Separate,

    /// <summary>One that E37 does not have.</summary>
    Unknown,
}

/// <summary>A frame went onto a link.</summary>
/// <param name="Stamp">Where and when.</param>
/// <param name="Link">The link.</param>
/// <param name="Connection">Which connection over it, from one. It goes up each time the two ends meet again.</param>
/// <param name="From">Who sent it.</param>
/// <param name="Kind">What it is for.</param>
/// <param name="Stream">The stream, for a message.</param>
/// <param name="Function">The function, for a message.</param>
/// <param name="ReplyExpected">Whether the sender waits for an answer.</param>
/// <param name="Answers">The event with the frame it answers, if it answers one.</param>
/// <param name="Bytes">All of it, with the four bytes of its length.</param>
public sealed record FrameSent(
    TraceStamp Stamp,
    Id<Link> Link,
    int Connection,
    EndpointRole From,
    FrameKind Kind,
    byte Stream,
    byte Function,
    bool ReplyExpected,
    long? Answers,
    ReadOnlyMemory<byte> Bytes) : TraceEvent(Stamp)
{
    /// <summary>Gets what people call it: S2F41, or Select.req.</summary>
    public string Name => Kind switch
    {
        FrameKind.Data => $"S{Stream}F{Function}",
        FrameKind.SelectRequest => "Select.req",
        FrameKind.SelectResponse => "Select.rsp",
        FrameKind.DeselectRequest => "Deselect.req",
        FrameKind.DeselectResponse => "Deselect.rsp",
        FrameKind.LinktestRequest => "Linktest.req",
        FrameKind.LinktestResponse => "Linktest.rsp",
        FrameKind.Reject => "Reject.req",
        FrameKind.Separate => "Separate.req",
        _ => "?",
    };
}

/// <summary>How far a link is.</summary>
public enum LinkState
{
    /// <summary>There is no connection.</summary>
    NotConnected,

    /// <summary>There is a connection, and no session over it.</summary>
    Connected,

    /// <summary>Messages can go.</summary>
    Selected,
}

/// <summary>One end of a link sees it in another state.</summary>
/// <param name="Stamp">Where and when.</param>
/// <param name="Link">The link.</param>
/// <param name="End">Whose view it is. The two ends do not learn of it at the same moment.</param>
/// <param name="State">What it sees.</param>
public sealed record LinkChanged(TraceStamp Stamp, Id<Link> Link, EndpointRole End, LinkState State) : TraceEvent(Stamp);

/// <summary>What a machine thinks of the host.</summary>
public enum MachineState
{
    /// <summary>The two have not agreed to communicate.</summary>
    NotCommunicating,

    /// <summary>It takes no part.</summary>
    Offline,

    /// <summary>The host may read, and the operator has control.</summary>
    OnlineLocal,

    /// <summary>The host has control.</summary>
    OnlineRemote,
}

/// <summary>A machine is in another state.</summary>
public sealed record MachineChanged(TraceStamp Stamp, Id<Endpoint> Machine, MachineState State) : TraceEvent(Stamp);

/// <summary>An alarm of a machine was set or cleared, whether or not the host hears of it.</summary>
public sealed record AlarmChanged(TraceStamp Stamp, Id<Endpoint> Machine, ulong Alarm, bool IsSet) : TraceEvent(Stamp);

/// <summary>What was made to go wrong on a link.</summary>
public enum FaultKind
{
    /// <summary>A message was not sent.</summary>
    Lost,

    /// <summary>A message was held back, and is sent later.</summary>
    Late,

    /// <summary>The content of a message was spoiled.</summary>
    Corrupt,

    /// <summary>Only half of a message was sent.</summary>
    Stalled,

    /// <summary>The cable was cut.</summary>
    Cut,
}

/// <summary>Something went wrong on a link because the scenario wants that.</summary>
/// <param name="Stamp">Where it stands. The node is the one that sent the message, and not the one that spoiled it.</param>
/// <param name="Link">The link.</param>
/// <param name="From">Who sent the message, or nobody for a cable that was cut.</param>
/// <param name="Fault">What went wrong.</param>
/// <param name="Stream">The stream of the message.</param>
/// <param name="Function">The function of the message.</param>
public sealed record FaultHappened(TraceStamp Stamp, Id<Link> Link, EndpointRole? From, FaultKind Fault, byte Stream = 0, byte Function = 0) : TraceEvent(Stamp)
{
    /// <summary>Gets what people call the message, or nothing.</summary>
    public string Name => From is null ? string.Empty : $"S{Stream}F{Function}";
}

/// <summary>The run is over. Nothing comes after it.</summary>
public sealed record RunEnded(TraceStamp Stamp, RunResult Result) : TraceEvent(Stamp);

/// <summary>Where events of a run are written.</summary>
public interface ITraceSink
{
    /// <summary>Gets the place that the next event will have.</summary>
    long Next { get; }

    /// <summary>Adds one.</summary>
    /// <param name="make">Makes the event. It is called once, at once, and nothing else is added meanwhile.</param>
    /// <param name="machine">The machine that it is about. What no node did has the lot that this machine has.</param>
    /// <returns>The event.</returns>
    T Add<T>(Func<TraceStamp, T> make, Id<Endpoint>? machine = null)
        where T : TraceEvent;
}

/// <summary>What happened in a run, in one order, from its beginning.</summary>
/// <remarks>
/// It is read and not listened to: a window asks for what is new as often as it draws, and a run never waits
/// for a window. A line that runs all night has more than fits, so the oldest go when there are too many.
/// </remarks>
public interface ITraceLog
{
    /// <summary>How many events are kept at the least. Before that none is gone.</summary>
    public const int MostKept = 100_000;

    /// <summary>Gets how many events there were. The last one has this place.</summary>
    long Count { get; }

    /// <summary>Gets the place of the first one that is still here.</summary>
    long First { get; }

    /// <summary>Reads some of them. Those that are gone are left out.</summary>
    /// <param name="after">The place of the last one that is known already, or nought.</param>
    /// <param name="most">How many at the most.</param>
    IReadOnlyList<TraceEvent> Read(long after = 0, int most = int.MaxValue);

    /// <summary>Waits until there is something after a place.</summary>
    Task WaitAsync(long after, CancellationToken cancellationToken = default);
}

/// <summary>Reads what is in a frame, when somebody looks.</summary>
public interface IFrameReader
{
    /// <summary>Gets the name that the standard has for a message, or nothing.</summary>
    string? NameOf(FrameSent frame);

    /// <summary>Writes a message as SML. It is empty for a frame without a message.</summary>
    /// <remarks>A body that cannot be read says so. It is what a run may be about.</remarks>
    string ToSml(FrameSent frame);

    /// <summary>Writes a message as JSON, for a program that somebody writes. It is empty for a frame without a message, and for a body that cannot be read.</summary>
    string ToJson(FrameSent frame);

    /// <summary>Finds what a message is about: the number of the event that it reports or of its alarm, or the name of the command.</summary>
    /// <returns>That, or null for a message of another kind, and for one that does not say it.</returns>
    ParameterValue? SubjectOf(FrameSent frame);
}
