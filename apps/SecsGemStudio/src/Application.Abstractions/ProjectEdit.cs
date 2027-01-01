// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>One change to a project. The windows and an agent have the same ones.</summary>
/// <remarks>
/// A change to a thing brings the whole thing, as it is to be. What somebody else changed in the meantime is
/// not lost that way as long as the change says which revision it was made for.
/// </remarks>
public abstract record ProjectEdit
{
    private protected ProjectEdit()
    {
    }
}

/// <summary>Gives the project another name.</summary>
public sealed record RenameProject(string Name) : ProjectEdit;

/// <summary>Puts a host or a machine on the floor.</summary>
public sealed record AddEndpoint(Endpoint Endpoint) : ProjectEdit;

/// <summary>Makes another host or machine that has the same as one that is there, for every customer too.</summary>
/// <remarks>
/// The links of a machine come with it, each at a port of its own if it is TCP: two that wait at one port would be one too
/// many. Those of a host do not, because its machines have a host already. Lots that go to a machine go to its copy as well.
/// </remarks>
/// <param name="Endpoint">Who is copied.</param>
/// <param name="To">What names the copy.</param>
/// <param name="Name">What people call it.</param>
/// <param name="Placement">Where it stands.</param>
public sealed record CopyEndpoint(Id<Endpoint> Endpoint, Id<Endpoint> To, string Name, Placement Placement) : ProjectEdit
{
    /// <summary>Gives what names the link of the copy: both of its ends, and a number if that is taken.</summary>
    /// <param name="link">The link that is copied.</param>
    /// <param name="to">The copy.</param>
    /// <param name="isTaken">Whether there is one already.</param>
    public static Id<Link> LinkOf(Link link, Id<Endpoint> to, Func<Id<Link>, bool> isTaken)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(isTaken);

        // Room for a number behind it.
        var ends = $"{link.Host.Endpoint}-{to}";
        ends = ends[..Math.Min(ends.Length, Id<Link>.MaxLength - 8)].TrimEnd('-');

        for (var number = 1; ; number++)
        {
            if (new Id<Link>(number == 1 ? ends : $"{ends}-{number}") is var id && !isTaken(id))
            {
                return id;
            }
        }
    }
}

/// <summary>Changes a host or a machine: its name, its place, what it has.</summary>
public sealed record ChangeEndpoint(Endpoint Endpoint) : ProjectEdit;

/// <summary>Takes a host or a machine away, with its links. The nodes about it stay.</summary>
public sealed record RemoveEndpoint(Id<Endpoint> Endpoint) : ProjectEdit;

/// <summary>Joins a host and a machine.</summary>
public sealed record AddLink(Link Link) : ProjectEdit;

/// <summary>Changes a link: its ends, its times.</summary>
public sealed record ChangeLink(Link Link) : ProjectEdit;

/// <summary>Takes a link away.</summary>
public sealed record RemoveLink(Id<Link> Link) : ProjectEdit;

/// <summary>Begins a scenario with nothing in it.</summary>
public sealed record AddScenario(Id<Scenario> Scenario, string Name) : ProjectEdit;

/// <summary>Makes another scenario with the same in it as one that is there, for every customer too.</summary>
/// <param name="Scenario">What is copied.</param>
/// <param name="To">What names the copy.</param>
/// <param name="Name">What people call it.</param>
public sealed record CopyScenario(Id<Scenario> Scenario, Id<Scenario> To, string Name) : ProjectEdit;

/// <summary>Gives a scenario another name.</summary>
public sealed record RenameScenario(Id<Scenario> Scenario, string Name) : ProjectEdit;

/// <summary>Takes a scenario away.</summary>
public sealed record RemoveScenario(Id<Scenario> Scenario) : ProjectEdit;

/// <summary>Says which values a scenario keeps.</summary>
public sealed record SetVariables(Id<Scenario> Scenario, ValueList<ScenarioVariable> Variables) : ProjectEdit;

/// <summary>Puts a node into a scenario.</summary>
public sealed record AddNode(Id<Scenario> Scenario, Node Node) : ProjectEdit;

/// <summary>Changes a node: its machine, its fields. An edge at a port that this takes away goes with it.</summary>
public sealed record ChangeNode(Id<Scenario> Scenario, Node Node) : ProjectEdit;

/// <summary>Moves nodes on the canvas, each with the notes that are about it.</summary>
public sealed record MoveNodes(Id<Scenario> Scenario, ValueList<NodeMove> Moves) : ProjectEdit;

/// <summary>Where a node goes.</summary>
public readonly record struct NodeMove(Id<Node> Node, CanvasPoint To);

/// <summary>Takes nodes out of a scenario, with the edges at them.</summary>
public sealed record RemoveNodes(Id<Scenario> Scenario, ValueList<Id<Node>> Nodes) : ProjectEdit;

/// <summary>Joins an output to an input.</summary>
public sealed record Connect(Id<Scenario> Scenario, Edge Edge) : ProjectEdit;

/// <summary>Takes an edge away.</summary>
public sealed record Disconnect(Id<Scenario> Scenario, Edge Edge) : ProjectEdit;

/// <summary>Puts nodes under a title, or changes such a group. A node leaves the group it was in.</summary>
public sealed record PutGroup(Id<Scenario> Scenario, NodeGroup Group) : ProjectEdit;

/// <summary>Takes the title away. The nodes stay.</summary>
public sealed record RemoveGroup(Id<Scenario> Scenario, Id<NodeGroup> Group) : ProjectEdit;

/// <summary>Puts a note on the canvas, or another in its place.</summary>
public sealed record PutNote(Id<Scenario> Scenario, Note Note) : ProjectEdit;

/// <summary>Throws a note away.</summary>
public sealed record RemoveNote(Id<Scenario> Scenario, Id<Note> Note) : ProjectEdit;

/// <summary>Writes a message down, or writes it anew.</summary>
public sealed record PutMessage(MessageTemplate Message) : ProjectEdit;

/// <summary>Gives a message another name, wherever a step speaks of it too.</summary>
public sealed record RenameMessage(Id<MessageTemplate> Message, Id<MessageTemplate> To) : ProjectEdit;

/// <summary>Takes a message away.</summary>
public sealed record RemoveMessage(Id<MessageTemplate> Message) : ProjectEdit;

/// <summary>Puts something that the factory makes into the project, or another in its place, with its whole route.</summary>
public sealed record PutProduct(Product Product) : ProjectEdit;

/// <summary>Takes a product away. Its machines and scenarios stay.</summary>
public sealed record RemoveProduct(Id<Product> Product) : ProjectEdit;

/// <summary>Says how the factory is kept busy.</summary>
public sealed record SetPlan(ProductionPlan Plan) : ProjectEdit;

/// <summary>Adds a customer, for whom nothing is different unless it says so.</summary>
public sealed record AddCustomer(CustomerProfile Customer) : ProjectEdit;

/// <summary>Gives a customer another name.</summary>
public sealed record RenameCustomer(Id<CustomerProfile> Customer, string Name) : ProjectEdit;

/// <summary>Puts a customer in the place of the one with the same identifier, with all that is different for them.</summary>
/// <remarks>To change what one of them has, make the change <see cref="EditRequest.Customer">as theirs</see>.</remarks>
public sealed record ChangeCustomer(CustomerProfile Customer) : ProjectEdit;

/// <summary>Takes a customer away, with all that is different for them.</summary>
public sealed record RemoveCustomer(Id<CustomerProfile> Customer) : ProjectEdit;
