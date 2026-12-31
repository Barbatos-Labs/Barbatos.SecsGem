// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Text.Json.Serialization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Shapes;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>A change as an agent writes it: something is put there, whether it is new or not.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RenameProjectEdit), "renameProject")]
[JsonDerivedType(typeof(PutEndpointEdit), "putEndpoint")]
[JsonDerivedType(typeof(RemoveEndpointEdit), "removeEndpoint")]
[JsonDerivedType(typeof(PutLinkEdit), "putLink")]
[JsonDerivedType(typeof(RemoveLinkEdit), "removeLink")]
[JsonDerivedType(typeof(PutScenarioEdit), "putScenario")]
[JsonDerivedType(typeof(RemoveScenarioEdit), "removeScenario")]
[JsonDerivedType(typeof(SetVariablesEdit), "setVariables")]
[JsonDerivedType(typeof(PutNodesEdit), "putNodes")]
[JsonDerivedType(typeof(RemoveNodesEdit), "removeNodes")]
[JsonDerivedType(typeof(ConnectEdit), "connect")]
[JsonDerivedType(typeof(DisconnectEdit), "disconnect")]
[JsonDerivedType(typeof(PutGroupEdit), "putGroup")]
[JsonDerivedType(typeof(RemoveGroupEdit), "removeGroup")]
[JsonDerivedType(typeof(PutNoteEdit), "putNote")]
[JsonDerivedType(typeof(RemoveNoteEdit), "removeNote")]
[JsonDerivedType(typeof(PutMessageEdit), "putMessage")]
[JsonDerivedType(typeof(RemoveMessageEdit), "removeMessage")]
[JsonDerivedType(typeof(PutCustomerEdit), "putCustomer")]
[JsonDerivedType(typeof(RemoveCustomerEdit), "removeCustomer")]
internal abstract record AgentEdit;

internal sealed record RenameProjectEdit(string Name) : AgentEdit;

internal sealed record PutEndpointEdit : AgentEdit
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required EndpointRole Role { get; init; }

    [Description("What it looks like from above.")]
    public EndpointArchetype? Archetype { get; init; }

    [Description("Metres to the right. Leave x and z out, and Studio finds a place.")]
    public double? X { get; init; }

    [Description("Metres to the front.")]
    public double? Z { get; init; }

    [Description("What a machine has: variables, constants, events, reports, alarms and commands. Left out, it stays as it is. Put here, it replaces all of it.")]
    public EquipmentFile? Definition { get; init; }
}

internal sealed record RemoveEndpointEdit(string Id) : AgentEdit;

internal sealed record PutLinkEdit(LinkFile Link) : AgentEdit;

internal sealed record RemoveLinkEdit(string Id) : AgentEdit;

internal sealed record PutScenarioEdit(string Id, string Name) : AgentEdit;

internal sealed record RemoveScenarioEdit(string Id) : AgentEdit;

internal sealed record SetVariablesEdit(string Scenario, VariableValueFile[] Variables) : AgentEdit;

internal sealed record PutNodesEdit(
    string Scenario,
    [property: Description("Each replaces the node with its id, or is new. Studio finds a place on the canvas for the new ones.")] NodeFile[] Nodes) : AgentEdit;

internal sealed record RemoveNodesEdit(string Scenario, string[] Nodes) : AgentEdit;

internal sealed record ConnectEdit(
    string Scenario,
    [property: Description("Each from an output to an input, both written as node.port, for example start.next to connect.in.")] EdgeFile[] Edges) : AgentEdit;

internal sealed record DisconnectEdit(string Scenario, EdgeFile[] Edges) : AgentEdit;

internal sealed record PutGroupEdit(string Scenario, GroupFile Group) : AgentEdit;

internal sealed record RemoveGroupEdit(string Scenario, string Id) : AgentEdit;

internal sealed record PutNoteEdit(
    string Scenario,
    [property: Description("A note for people, in plain text. With 'node' it stands over that node and goes where it goes. Studio finds a place for a new one.")] NoteFile Note) : AgentEdit;

internal sealed record RemoveNoteEdit(string Scenario, string Id) : AgentEdit;

internal sealed record PutMessageEdit(string Id, [property: Description("The whole message as SML.")] string Sml) : AgentEdit;

internal sealed record RemoveMessageEdit(string Id) : AgentEdit;

[Description("Adds a customer or gives one another name. What is different for them comes with a call of its own that has 'customer' in it.")]
internal sealed record PutCustomerEdit(string Id, string Name) : AgentEdit;

internal sealed record RemoveCustomerEdit(string Id) : AgentEdit;

/// <summary>Says what an agent wrote in the changes that Studio knows.</summary>
internal sealed class AgentEditReader
{
    private readonly List<ProjectEdit> _edits = [];
    private readonly List<int> _writtenAt = [];
    private readonly Dictionary<Id<Endpoint>, Endpoint> _endpoints;
    private readonly Dictionary<Id<Link>, Link> _links;
    private readonly HashSet<Id<CustomerProfile>> _customers;
    private readonly Dictionary<Id<Scenario>, Dictionary<Id<Node>, Node>> _nodes;
    private readonly HashSet<(Id<Scenario> Scenario, Id<Node> Node)> _unplaced = [];
    private readonly Dictionary<(Id<Scenario> Scenario, Id<Note> Note), Note> _notes;
    private readonly HashSet<(Id<Scenario> Scenario, Id<Note> Note)> _unplacedNotes = [];
    private readonly HashSet<Id<Endpoint>> _homeless = [];

    private AgentEditReader(SimulationProject project, ValueList<CustomerProfile> customers)
    {
        _customers = [.. customers.Select(customer => customer.Id)];
        _endpoints = project.Endpoints.ToDictionary(endpoint => endpoint.Id);
        _links = project.Links.ToDictionary(link => link.Id);
        _nodes = project.Scenarios.ToDictionary(scenario => scenario.Id, scenario => scenario.Nodes.ToDictionary(node => node.Id));
        _notes = project.Scenarios.SelectMany(scenario => scenario.Notes.Select(note => (scenario.Id, Note: note))).ToDictionary(note => (note.Id, note.Note.Id), note => note.Note);
    }

    /// <summary>Gets the changes.</summary>
    public IReadOnlyList<ProjectEdit> Edits => _edits;

    /// <summary>Gets the new nodes, which have no place on the canvas yet.</summary>
    public IReadOnlySet<(Id<Scenario> Scenario, Id<Node> Node)> Unplaced => _unplaced;

    /// <summary>Gets the new notes, which have no place on the canvas yet.</summary>
    public IReadOnlySet<(Id<Scenario> Scenario, Id<Note> Note)> UnplacedNotes => _unplacedNotes;

    /// <summary>Gets the new endpoints, which have no place on the floor yet.</summary>
    public IReadOnlySet<Id<Endpoint>> Homeless => _homeless;

    /// <summary>Reads them, one after the other: what one of them makes, the next one knows.</summary>
    /// <exception cref="FormatException">One of them says what cannot be. Its number is in the text.</exception>
    /// <exception cref="AgentRefusal">One of them is not an agent's to do.</exception>
    public static AgentEditReader Read(IReadOnlyList<AgentEdit> written, SimulationProject project, ValueList<CustomerProfile> customers)
    {
        var reader = new AgentEditReader(project, customers);

        for (var number = 0; number < written.Count; number++)
        {
            try
            {
                foreach (var edit in reader.Read(written[number] ?? throw new FormatException("There is nothing.")))
                {
                    reader._edits.Add(edit);
                    reader._writtenAt.Add(number);
                }
            }
            catch (Exception exception) when (exception is FormatException or ArgumentException)
            {
                throw new FormatException($"edits[{number}]: {exception.Message}");
            }
        }

        return reader;
    }

    /// <summary>Finds which of those that the agent wrote a change came from.</summary>
    public int? WrittenAt(int? edit) => edit is { } at && at < _writtenAt.Count ? _writtenAt[at] : null;

    private IEnumerable<ProjectEdit> Read(AgentEdit edit) => edit switch
    {
        RenameProjectEdit rename => [new RenameProject(rename.Name)],
        PutEndpointEdit put => [Put(put)],
        RemoveEndpointEdit remove => [new RemoveEndpoint(Forget(_endpoints, FromShape.Id<Endpoint>(remove.Id)))],
        PutLinkEdit put => [Put(FromShape.Link(put.Link))],
        RemoveLinkEdit remove => [new RemoveLink(Forget(_links, FromShape.Id<Link>(remove.Id)))],
        PutScenarioEdit put => [Put(FromShape.Id<Scenario>(put.Id), put.Name)],
        RemoveScenarioEdit remove => [new RemoveScenario(Forget(_nodes, FromShape.Id<Scenario>(remove.Id)))],
        SetVariablesEdit set => [new SetVariables(
            FromShape.Id<Scenario>(set.Scenario),
            FromShape.Map(set.Variables, variable => new ScenarioVariable(FromShape.Name(variable.Name), variable.Value)))],
        PutNodesEdit put => FromShape.Map(put.Nodes, node => Put(FromShape.Id<Scenario>(put.Scenario), node)),
        RemoveNodesEdit remove => [Remove(FromShape.Id<Scenario>(remove.Scenario), FromShape.Map(remove.Nodes, FromShape.Id<Node>))],
        ConnectEdit connect => FromShape.Map(connect.Edges, edge => new Connect(FromShape.Id<Scenario>(connect.Scenario), EdgeOf(edge))),
        DisconnectEdit disconnect => FromShape.Map(disconnect.Edges, edge => new Disconnect(FromShape.Id<Scenario>(disconnect.Scenario), EdgeOf(edge))),
        PutGroupEdit put => [new PutGroup(FromShape.Id<Scenario>(put.Scenario), FromShape.Group(put.Group))],
        RemoveGroupEdit remove => [new RemoveGroup(FromShape.Id<Scenario>(remove.Scenario), FromShape.Id<NodeGroup>(remove.Id))],
        PutNoteEdit put => [Put(FromShape.Id<Scenario>(put.Scenario), put.Note)],
        RemoveNoteEdit remove => [new RemoveNote(FromShape.Id<Scenario>(remove.Scenario), Forget(FromShape.Id<Scenario>(remove.Scenario), FromShape.Id<Note>(remove.Id)))],
        PutMessageEdit put => [new PutMessage(new MessageTemplate { Id = FromShape.Id<MessageTemplate>(put.Id), Sml = put.Sml })],
        RemoveMessageEdit remove => [new RemoveMessage(FromShape.Id<MessageTemplate>(remove.Id))],
        PutCustomerEdit put => [Put(FromShape.Id<CustomerProfile>(put.Id), FromShape.Name(put.Name))],
        RemoveCustomerEdit remove => [Remove(FromShape.Id<CustomerProfile>(remove.Id))],
        _ => throw new ArgumentOutOfRangeException(nameof(edit), edit, "Nobody wrote what this change is."),
    };

    private ProjectEdit Put(PutEndpointEdit put)
    {
        var id = FromShape.Id<Endpoint>(put.Id);
        var isNew = !_endpoints.TryGetValue(id, out var endpoint);
        endpoint = (endpoint ?? new Endpoint { Id = id, Name = put.Name, Role = put.Role }) with { Name = put.Name, Role = put.Role };
        endpoint = endpoint with
        {
            Archetype = put.Archetype ?? endpoint.Archetype,
            Placement = new Placement(put.X ?? endpoint.Placement.X, put.Z ?? endpoint.Placement.Z, endpoint.Placement.Rotation),
            Definition = put.Definition is null ? endpoint.Definition : FromShape.Definition(put.Definition),
        };

        if (isNew && put.X is null && put.Z is null)
        {
            _homeless.Add(id);
        }

        _endpoints[id] = endpoint;
        return isNew ? new AddEndpoint(endpoint) : new ChangeEndpoint(endpoint);
    }

    private ProjectEdit Put(Link link)
    {
        // An order that goes to a real machine by mistake is an accident. Only a person lets a link out of Studio.
        if (link.Transport is TcpTransport && _links.GetValueOrDefault(link.Id)?.Transport != link.Transport)
        {
            throw new AgentRefusal("A link that leads out of Studio is a person's to make. Leave 'tcp' out, and ask the user.");
        }

        var isNew = !_links.ContainsKey(link.Id);
        _links[link.Id] = link;
        return isNew ? new AddLink(link) : new ChangeLink(link);
    }

    private ProjectEdit Put(Id<CustomerProfile> id, string name)
        => _customers.Add(id) ? new AddCustomer(new CustomerProfile { Id = id, Name = name }) : new RenameCustomer(id, name);

    private ProjectEdit Put(Id<Scenario> id, string name)
        => _nodes.TryAdd(id, []) ? new AddScenario(id, name) : new RenameScenario(id, name);

    private ProjectEdit Put(Id<Scenario> scenario, NodeFile written)
    {
        // Without the scenario the change is refused, and that says so better than this could.
        var nodes = _nodes.GetValueOrDefault(scenario) ?? [];
        var node = FromShape.Node(written, []);
        var isNew = !nodes.TryGetValue(node.Id, out var before);

        if (isNew)
        {
            _unplaced.Add((scenario, node.Id));
        }

        nodes[node.Id] = node = node with { Position = before?.Position ?? default };
        return isNew ? new AddNode(scenario, node) : new ChangeNode(scenario, node);
    }

    private PutNote Put(Id<Scenario> scenario, NoteFile written)
    {
        var note = FromShape.Note(written, null);

        if (_notes.TryGetValue((scenario, note.Id), out var before))
        {
            note = note with { Position = before.Position, Width = before.Width, Height = before.Height };
        }
        else
        {
            _unplacedNotes.Add((scenario, note.Id));
        }

        _notes[(scenario, note.Id)] = note;
        return new PutNote(scenario, note);
    }

    private Id<Note> Forget(Id<Scenario> scenario, Id<Note> note)
    {
        _notes.Remove((scenario, note));
        _unplacedNotes.Remove((scenario, note));
        return note;
    }

    private RemoveNodes Remove(Id<Scenario> scenario, ValueList<Id<Node>> nodes)
    {
        foreach (var node in nodes)
        {
            _nodes.GetValueOrDefault(scenario)?.Remove(node);
            _unplaced.Remove((scenario, node));
        }

        return new RemoveNodes(scenario, nodes);
    }

    private RemoveCustomer Remove(Id<CustomerProfile> customer)
    {
        _customers.Remove(customer);
        return new RemoveCustomer(customer);
    }

    private static Edge EdgeOf(EdgeFile edge) => new(FromShape.Port(edge.From), FromShape.Port(edge.To));

    private static Id<T> Forget<T, TValue>(Dictionary<Id<T>, TValue> known, Id<T> id)
    {
        known.Remove(id);
        return id;
    }
}
