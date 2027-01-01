// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>What goes through a port. Two ports of different kinds are never joined.</summary>
public enum PortKind
{
    /// <summary>Which step comes next.</summary>
    Flow,

    /// <summary>Which machine.</summary>
    Endpoint,

    /// <summary>A message.</summary>
    Message,

    /// <summary>An item of a message.</summary>
    Item,

    /// <summary>A text, a number, yes or no.</summary>
    Value,
}

/// <summary>Which way it goes through a port.</summary>
public enum PortDirection
{
    /// <summary>Into the node. On the left.</summary>
    Input,

    /// <summary>Out of the node. On the right.</summary>
    Output,
}

/// <summary>A port that a type of node has.</summary>
/// <param name="Name">Its name, which no other port in the same direction has.</param>
/// <param name="Kind">What goes through it.</param>
/// <param name="Direction">Which way.</param>
/// <param name="IsRequired">Whether the node cannot run with nothing at it.</param>
public sealed record PortDefinition(string Name, PortKind Kind, PortDirection Direction, bool IsRequired = false)
{
    /// <summary>Gets a value indicating whether more than one edge may end here.</summary>
    /// <remarks>
    /// Many steps may lead to one, and one value may go to many. What cannot be is two steps that are both
    /// next, for which there is a node of its own, and two values for one field.
    /// </remarks>
    public bool TakesMany => (Kind == PortKind.Flow) == (Direction == PortDirection.Input);

    /// <summary>Gets a value indicating whether going this way means that something did not work.</summary>
    /// <remarks>Somebody who joins nothing to it did not think of it, so a run that goes this way fails there.</remarks>
    public bool IsTrouble { get; init; }
}

/// <summary>What a field of a node holds.</summary>
public enum ParameterKind
{
    /// <summary>A text.</summary>
    Text,

    /// <summary>A text, a number, or yes or no.</summary>
    Value,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A whole number that is not less than zero.</summary>
    Count,

    /// <summary>Yes or no.</summary>
    Flag,

    /// <summary>A time in seconds of the simulated clock.</summary>
    Seconds,

    /// <summary>One of a few words.</summary>
    Choice,

    /// <summary>Several texts.</summary>
    Texts,

    /// <summary>A message, or the body of one, as SML.</summary>
    Sml,

    /// <summary>A stream and a function, such as S6F11.</summary>
    StreamFunction,

    /// <summary>A CEID of the machine.</summary>
    Event,

    /// <summary>Several CEIDs of the machine.</summary>
    Events,

    /// <summary>An ALID of the machine.</summary>
    Alarm,

    /// <summary>The name of a remote command of the machine.</summary>
    Command,

    /// <summary>Several VIDs of the machine.</summary>
    Variables,

    /// <summary>Several ECIDs of the machine.</summary>
    Constants,

    /// <summary>Several groups of a <c>name</c> and a <c>value</c>.</summary>
    NamedValues,

    /// <summary>Several groups of an <c>id</c> and its <c>variables</c>.</summary>
    Reports,

    /// <summary>Several groups of an <c>event</c> and its <c>reports</c>.</summary>
    EventReports,

    /// <summary>Another scenario of the project.</summary>
    Scenario,

    /// <summary>A message template of the project.</summary>
    MessageTemplate,

    /// <summary>A variable of the scenario.</summary>
    ScenarioVariable,
}

/// <summary>A field that a type of node has.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Kind">What it holds.</param>
/// <param name="IsRequired">Whether the node cannot run without it.</param>
public sealed record ParameterDefinition(string Name, ParameterKind Kind, bool IsRequired = false)
{
    /// <summary>Gets what it is when nobody wrote anything, or nothing.</summary>
    public ParameterValue? Default { get; init; }

    /// <summary>Gets the least that a <see cref="ParameterKind.Count"/> may be.</summary>
    public uint Least { get; init; }

    /// <summary>Gets the most that a <see cref="ParameterKind.Count"/> may be.</summary>
    public uint Most { get; init; } = uint.MaxValue;

    /// <summary>Gets the words to choose from, for a <see cref="ParameterKind.Choice"/>.</summary>
    public ValueList<string> Choices { get; init; } = [];
}

/// <summary>Whose doing a node is.</summary>
public enum NodeSide
{
    /// <summary>Nobody's: it steers the scenario.</summary>
    None,

    /// <summary>The host's.</summary>
    Host,

    /// <summary>The machine's.</summary>
    Equipment,

    /// <summary>Of the one that a field of the node says.</summary>
    Either,
}

/// <summary>Which end does the work of a node, where a field of it says from whom a message is.</summary>
public enum NodeActor
{
    /// <summary>The one it is from.</summary>
    Sender,

    /// <summary>The other one, at which it arrives.</summary>
    Receiver,

    /// <summary>Neither. It looks at what goes over the link.</summary>
    Nobody,
}

/// <summary>A kind of node: its ports, its fields, and what it does in a sentence.</summary>
/// <remarks>It says nothing about how it is done. That is the engine's.</remarks>
public sealed class NodeType
{
    /// <summary>The port that says which machine a node is about. It goes before what is set on the node.</summary>
    public const string MachinePort = "machine";

    /// <summary>Gets what names it. The part before the first dot is its category.</summary>
    public required string Key { get; init; }

    /// <summary>Gets its version. It goes up when an older node has to be read in another way.</summary>
    public int Version { get; init; } = 1;

    /// <summary>Gets what it does, in English. A window shows its own words, by the key.</summary>
    public required string Summary { get; init; }

    /// <summary>Gets the messages it is about, such as S1F13, or an empty text.</summary>
    public string Messages { get; init; } = string.Empty;

    /// <summary>Gets whose doing it is.</summary>
    public NodeSide Side { get; init; }

    /// <summary>Gets which end does it, for a node that is <see cref="NodeSide.Either"/>'s.</summary>
    public NodeActor Actor { get; init; }

    /// <summary>Gets a value indicating whether it is about the lot that a machine has, and so only for a step of a route.</summary>
    public bool NeedsLot { get; init; }

    /// <summary>Gets a value indicating whether it has to know which machine is meant.</summary>
    public bool NeedsEndpoint { get; init; }

    /// <summary>Gets a value indicating whether it stops until somebody else does something.</summary>
    /// <remarks>That may never happen, where an answer that does not come is what T3 is for.</remarks>
    public bool IsWait { get; init; }

    /// <summary>Gets a value indicating whether it does something with a machine or a link by itself.</summary>
    /// <remarks>That can be done at any moment of a run, without a step for it. What waits, listens or leads somewhere means nothing without the others.</remarks>
    public bool IsDeed => NeedsEndpoint && !IsWait && Ports.Any(port => port is { Kind: PortKind.Flow, Direction: PortDirection.Input });

    /// <summary>Gets a value indicating whether a run comes by it. One that only gives a value is asked for that by others.</summary>
    public bool IsOnAWay => Ports.Any(port => port.Kind == PortKind.Flow);

    /// <summary>Gets the ports that every node of this type has.</summary>
    public ValueList<PortDefinition> Ports { get; init; } = [];

    /// <summary>Gets what gives the ports that depend on the fields of one node, if some do.</summary>
    public Func<Node, IEnumerable<PortDefinition>>? PortsFromFields { get; init; }

    /// <summary>Gets its fields.</summary>
    public ValueList<ParameterDefinition> Parameters { get; init; } = [];

    /// <summary>Gets the fields of which one has to be filled, if there are such.</summary>
    public ValueList<string> NeedsOneOf { get; init; } = [];

    /// <summary>Gets the port that leads past a node of this type, where it is not the first that is no trouble.</summary>
    public string? Past { get; init; }

    /// <summary>Gets the part of the key that it shares with its neighbours.</summary>
    public string Category => Key.Split('.')[0];

    /// <summary>Gets the ports of one node of this type.</summary>
    public ValueList<PortDefinition> PortsOf(Node node)
        => PortsFromFields is null ? Ports : Ports.AddRange(PortsFromFields(node).DistinctBy(port => (port.Name, port.Direction)));

    /// <summary>Gets who does what one node of this type says, which Studio can only have somebody do who is its own.</summary>
    /// <returns>The role, or nothing if it takes nobody or both.</returns>
    public EndpointRole? ActorOf(Node node) => (Side, Actor) switch
    {
        (NodeSide.Host, _) => EndpointRole.Host,
        (NodeSide.Equipment, _) => EndpointRole.Equipment,
        (NodeSide.Either, NodeActor.Sender) => SenderOf(node),
        (NodeSide.Either, NodeActor.Receiver) => SenderOf(node) == EndpointRole.Host ? EndpointRole.Equipment : EndpointRole.Host,
        _ => null,
    };

    /// <summary>Gets the port through which a scenario goes on when the node is as if it were not there.</summary>
    /// <returns>The port, or nothing if every way ends here.</returns>
    public PortDefinition? WayPast(Node node)
        => PortsOf(node).Find(port => port is { Kind: PortKind.Flow, Direction: PortDirection.Output } && (Past is null ? !port.IsTrouble : port.Name == Past));

    /// <inheritdoc/>
    public override string ToString() => Key;

    private EndpointRole SenderOf(Node node)
        => (node["from"] ?? Parameters.Find(parameter => parameter.Name == "from")?.Default) is TextValue { Text: "equipment" } ? EndpointRole.Equipment : EndpointRole.Host;
}
