// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Domain.Customers;

/// <summary>What is different for one customer. All the rest is as the project has it.</summary>
/// <remarks>
/// A layer over the project and no copy of it: a scenario that is made better is better for every customer. What
/// is in it has an order of its own, so that the same differences are the same file whoever found them first.
/// </remarks>
public sealed record CustomerProfile
{
    /// <summary>Gets what names it.</summary>
    public required Id<CustomerProfile> Id { get; init; }

    /// <summary>Gets what people call the customer.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what is different about hosts and machines.</summary>
    public ValueList<EndpointOverride> Endpoints { get; init => field = value.OrderBy(change => change.Endpoint).ToValueList(); } = [];

    /// <summary>Gets what is different about links.</summary>
    public ValueList<LinkOverride> Links { get; init => field = value.OrderBy(change => change.Link).ToValueList(); } = [];

    /// <summary>Gets what is different about the steps of scenarios.</summary>
    public ValueList<NodeOverride> Nodes { get; init => field = value.OrderBy(change => change.Scenario).ThenBy(change => change.Node).ToValueList(); } = [];

    /// <summary>Gets a value indicating whether nothing is different.</summary>
    public bool IsEmpty => Endpoints.Count + Links.Count + Nodes.Count == 0;

    /// <summary>Looks for what is different about a host or a machine.</summary>
    /// <returns>It, or one in which nothing is.</returns>
    public EndpointOverride For(Id<Endpoint> endpoint)
        => Endpoints.Find(change => change.Endpoint == endpoint) ?? new EndpointOverride { Endpoint = endpoint };

    /// <summary>Looks for what is different about a link.</summary>
    /// <returns>It, or one in which nothing is.</returns>
    public LinkOverride For(Id<Link> link)
        => Links.Find(change => change.Link == link) ?? new LinkOverride { Link = link };

    /// <summary>Looks for what is different about a step.</summary>
    /// <returns>It, or one in which nothing is.</returns>
    public NodeOverride For(Id<Scenario> scenario, Id<Node> node)
        => Nodes.Find(change => change.Scenario == scenario && change.Node == node) ?? new NodeOverride { Scenario = scenario, Node = node };

    /// <summary>Puts what is different about a host or a machine. One in which nothing is goes.</summary>
    public CustomerProfile With(EndpointOverride change) => this with
    {
        Endpoints = Put(Endpoints.RemoveAll(other => other.Endpoint == change.Endpoint), change, change.IsEmpty),
    };

    /// <summary>Puts what is different about a link. One in which nothing is goes.</summary>
    public CustomerProfile With(LinkOverride change) => this with
    {
        Links = Put(Links.RemoveAll(other => other.Link == change.Link), change, change.IsEmpty),
    };

    /// <summary>Puts what is different about a step. One in which nothing is goes.</summary>
    public CustomerProfile With(NodeOverride change) => this with
    {
        Nodes = Put(Nodes.RemoveAll(other => other.Scenario == change.Scenario && other.Node == change.Node), change, change.IsEmpty),
    };

    private static ValueList<T> Put<T>(ValueList<T> others, T change, bool isEmpty) => isEmpty ? others : others.Add(change);
}

/// <summary>What is different about a host or a machine.</summary>
public sealed record EndpointOverride
{
    /// <summary>Gets which one.</summary>
    public required Id<Endpoint> Endpoint { get; init; }

    /// <summary>Gets who does the talking for it, if that is another.</summary>
    public EndpointDrive? Drive { get; init; }

    /// <summary>Gets the model it says it is, if that is another.</summary>
    public string? Model { get; init; }

    /// <summary>Gets the version it says it has, if that is another.</summary>
    public string? Revision { get; init; }

    /// <summary>Gets the numbers and names that are others.</summary>
    public Renumbering Numbers { get; init; } = Renumbering.None;

    /// <summary>Gets a value indicating whether nothing is different.</summary>
    public bool IsEmpty => this is { Drive: null, Model: null, Revision: null, Numbers.IsEmpty: true };

    /// <summary>Makes of ours what the customer has.</summary>
    public Endpoint ApplyTo(Endpoint ours)
    {
        if (IsEmpty)
        {
            return ours;
        }

        // A host has no more of a machine for one than it has for all.
        if (ours.Role == EndpointRole.Host)
        {
            return ours with { Drive = Drive ?? ours.Drive };
        }

        var definition = Numbers.Apply(ours.Definition);

        return ours with
        {
            Drive = Drive ?? ours.Drive,
            Definition = definition with { Model = Model ?? definition.Model, Revision = Revision ?? definition.Revision },
        };
    }
}

/// <summary>What is different about a link.</summary>
/// <remarks>Each by itself: a customer who has a T3 of their own has the T8 of all, whatever that becomes.</remarks>
public sealed record LinkOverride
{
    /// <summary>Gets which one.</summary>
    public required Id<Link> Link { get; init; }

    /// <summary>Gets whether the host connects or waits, if that is another way.</summary>
    public ConnectionMode? HostMode { get; init; }

    /// <summary>Gets whether the machine connects or waits, if that is another way.</summary>
    public ConnectionMode? EquipmentMode { get; init; }

    /// <summary>Gets the device id that the host has, if that is another.</summary>
    public ushort? HostDeviceId { get; init; }

    /// <summary>Gets the device id that the machine has, if that is another.</summary>
    public ushort? EquipmentDeviceId { get; init; }

    /// <summary>Gets how the two reach each other, if that is another way.</summary>
    public LinkTransport? Transport { get; init; }

    /// <summary>Gets how long a reply may take, if that is another time.</summary>
    public TimeSpan? T3 { get; init; }

    /// <summary>Gets how long to wait before connecting again, if that is another time.</summary>
    public TimeSpan? T5 { get; init; }

    /// <summary>Gets how long the answer to a control message may take, if that is another time.</summary>
    public TimeSpan? T6 { get; init; }

    /// <summary>Gets how long a connection may stay without being selected, if that is another time.</summary>
    public TimeSpan? T7 { get; init; }

    /// <summary>Gets how long a message may stop halfway, if that is another time.</summary>
    public TimeSpan? T8 { get; init; }

    /// <summary>Gets how often a Linktest goes out, if that is another time.</summary>
    public TimeSpan? LinkTest { get; init; }

    /// <summary>Gets how long a frame is on its way, if that is another time.</summary>
    public TimeSpan? Delay { get; init; }

    /// <summary>Gets a value indicating whether nothing is different.</summary>
    public bool IsEmpty => this == new LinkOverride { Link = Link };

    /// <summary>Makes of ours what the customer has.</summary>
    public Link ApplyTo(Link ours) => IsEmpty ? ours : ours with
    {
        Host = ours.Host with { Mode = HostMode ?? ours.Host.Mode, DeviceId = HostDeviceId ?? ours.Host.DeviceId },
        Equipment = ours.Equipment with { Mode = EquipmentMode ?? ours.Equipment.Mode, DeviceId = EquipmentDeviceId ?? ours.Equipment.DeviceId },
        Transport = Transport ?? ours.Transport,
        Timers = new LinkTimers
        {
            T3 = T3 ?? ours.Timers.T3,
            T5 = T5 ?? ours.Timers.T5,
            T6 = T6 ?? ours.Timers.T6,
            T7 = T7 ?? ours.Timers.T7,
            T8 = T8 ?? ours.Timers.T8,
            LinkTest = LinkTest ?? ours.Timers.LinkTest,
        },
        Delay = Delay ?? ours.Delay,
    };
}

/// <summary>What is different about a step of a scenario.</summary>
public sealed record NodeOverride
{
    /// <summary>Gets the scenario it is in.</summary>
    public required Id<Scenario> Scenario { get; init; }

    /// <summary>Gets which one.</summary>
    public required Id<Node> Node { get; init; }

    /// <summary>Gets whether the scenario goes past it, if that is another way.</summary>
    public bool? IsDisabled { get; init; }

    /// <summary>Gets the fields that hold something else, each of them once.</summary>
    /// <exception cref="ArgumentException">One of them is there twice.</exception>
    public ValueList<FieldOverride> Fields { get; init => field = Once(value); } = [];

    /// <summary>Gets a value indicating whether nothing is different.</summary>
    public bool IsEmpty => IsDisabled is null && Fields.Count == 0;

    /// <summary>Makes of ours what the customer has.</summary>
    /// <param name="ours">The step, with the numbers of the customer in it already.</param>
    public Node ApplyTo(Node ours) => IsEmpty ? ours : ours with
    {
        IsDisabled = IsDisabled ?? ours.IsDisabled,
        Parameters = Fields.Aggregate(ours.Parameters, (fields, change) => change.Value is not { } value
            ? fields.RemoveAll(field => field.Name == change.Name)
            : fields.Find(field => field.Name == change.Name) is null
                ? fields.Add(new Field(change.Name, value))
                : fields.Map(field => field.Name == change.Name ? new Field(change.Name, value) : field)),
    };

    /// <summary>Puts what a field holds, or leaves the field to what all have.</summary>
    /// <param name="name">The field.</param>
    /// <param name="change">What is different, or nothing if that is not.</param>
    public NodeOverride With(string name, FieldOverride? change)
    {
        var others = Fields.RemoveAll(field => field.Name == name);
        return this with { Fields = change is null ? others : others.Add(change) };
    }

    private static ValueList<FieldOverride> Once(ValueList<FieldOverride> fields)
    {
        var inOrder = fields.OrderBy(field => field.Name, StringComparer.Ordinal).ToValueList();

        for (var index = 1; index < inOrder.Count; index++)
        {
            if (inOrder[index - 1].Name == inOrder[index].Name)
            {
                throw new ArgumentException($"The field '{inOrder[index].Name}' is there twice.", nameof(fields));
            }
        }

        return inOrder;
    }
}

/// <summary>A field that holds something else.</summary>
/// <param name="Name">The field.</param>
/// <param name="Value">What it holds, or nothing if it is empty for this customer.</param>
public sealed record FieldOverride(string Name, ParameterValue? Value);
