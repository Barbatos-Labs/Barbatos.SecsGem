// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Text.Json.Serialization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Shapes;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>A change as an agent writes it: something is put there, whether it is new or not.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RenameProjectEdit), "renameProject")]
[JsonDerivedType(typeof(PutEndpointEdit), "putEndpoint")]
[JsonDerivedType(typeof(CopyEndpointEdit), "copyEndpoint")]
[JsonDerivedType(typeof(RemoveEndpointEdit), "removeEndpoint")]
[JsonDerivedType(typeof(PutLinkEdit), "putLink")]
[JsonDerivedType(typeof(RemoveLinkEdit), "removeLink")]
[JsonDerivedType(typeof(PutScenarioEdit), "putScenario")]
[JsonDerivedType(typeof(CopyScenarioEdit), "copyScenario")]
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
[JsonDerivedType(typeof(RenameMessageEdit), "renameMessage")]
[JsonDerivedType(typeof(RemoveMessageEdit), "removeMessage")]
[JsonDerivedType(typeof(PutProductEdit), "putProduct")]
[JsonDerivedType(typeof(RemoveProductEdit), "removeProduct")]
[JsonDerivedType(typeof(SetPlanEdit), "setPlan")]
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

[Description("Makes another host or machine that has the same, for every customer too. The links of a machine come with it. Studio finds a place on the floor for it.")]
internal sealed record CopyEndpointEdit(string Id, string NewId, string Name) : AgentEdit;

internal sealed record RemoveEndpointEdit(string Id) : AgentEdit;

internal sealed record PutLinkEdit(LinkFile Link) : AgentEdit;

internal sealed record RemoveLinkEdit(string Id) : AgentEdit;

internal sealed record PutScenarioEdit(string Id, string Name) : AgentEdit;

[Description("Makes another scenario with the same in it, for every customer too.")]
internal sealed record CopyScenarioEdit(string Id, string NewId, string Name) : AgentEdit;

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

internal sealed record RenameMessageEdit(string Id, [property: Description("The name it has from now on. The nodes that speak of it follow.")] string NewId) : AgentEdit;

internal sealed record RemoveMessageEdit(string Id) : AgentEdit;

[Description("Puts something that the factory makes, with its whole route, whether it is new or not. What is left out of it is what a new product has, and not what this one had.")]
internal sealed record PutProductEdit(string Id, ProductFile Product) : AgentEdit;

internal sealed record RemoveProductEdit(string Id) : AgentEdit;

[Description("Says how the factory is kept busy. What is left out is what a new plan has, and not what this one had: without 'lots' it never stops.")]
internal sealed record SetPlanEdit(PlanFile Plan) : AgentEdit;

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
    private readonly HashSet<Id<Endpoint>> _outside;

    private AgentEditReader(SimulationProject project, SimulationProject ofAll)
    {
        _customers = [.. ofAll.Customers.Select(customer => customer.Id)];

        // For one customer it may be another way than for all, and a copy is made for every one of them.
        _outside = [.. ofAll.Links
            .Where(link => link.Transport is TcpTransport || ofAll.Customers.Any(customer => customer.For(link.Id).Transport is TcpTransport))
            .Select(link => link.Equipment.Endpoint)];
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
    /// <param name="written">What the agent wrote.</param>
    /// <param name="project">The project as the agent sees it, which may be as a customer has it.</param>
    /// <param name="ofAll">The project itself.</param>
    public static AgentEditReader Read(IReadOnlyList<AgentEdit> written, SimulationProject project, SimulationProject ofAll)
    {
        var reader = new AgentEditReader(project, ofAll);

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
        CopyEndpointEdit copy => [Copy(FromShape.Id<Endpoint>(copy.Id), FromShape.Id<Endpoint>(copy.NewId), copy.Name)],
        RemoveEndpointEdit remove => [new RemoveEndpoint(Forget(_endpoints, FromShape.Id<Endpoint>(remove.Id)))],
        PutLinkEdit put => [Put(FromShape.Link(put.Link))],
        RemoveLinkEdit remove => [new RemoveLink(Forget(_links, FromShape.Id<Link>(remove.Id)))],
        PutScenarioEdit put => [Put(FromShape.Id<Scenario>(put.Id), put.Name)],
        CopyScenarioEdit copy => [Copy(FromShape.Id<Scenario>(copy.Id), FromShape.Id<Scenario>(copy.NewId), copy.Name)],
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
        RenameMessageEdit rename => [new RenameMessage(FromShape.Id<MessageTemplate>(rename.Id), FromShape.Id<MessageTemplate>(rename.NewId))],
        RemoveMessageEdit remove => [new RemoveMessage(FromShape.Id<MessageTemplate>(remove.Id))],
        PutProductEdit put => [new PutProduct(FromShape.Product(FromShape.Id<Product>(put.Id), put.Product))],
        RemoveProductEdit remove => [new RemoveProduct(FromShape.Id<Product>(remove.Id))],
        SetPlanEdit set => [new SetPlan(FromShape.Plan(set.Plan))],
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

    private CopyEndpoint Copy(Id<Endpoint> id, Id<Endpoint> to, string name)
    {
        if (_outside.Contains(id))
        {
            throw new AgentRefusal("A link of this machine leads out of Studio, and one more of those is a person's to make. Ask the user.");
        }

        // If there is none, or there is one with that name, the change is refused, and that says so.
        if (_endpoints.TryGetValue(id, out var endpoint) && _endpoints.TryAdd(to, endpoint with { Id = to, Name = name }))
        {
            _homeless.Add(to);

            foreach (var link in _links.Values.Where(link => link.Equipment.Endpoint == id).ToList())
            {
                var copy = CopyEndpoint.LinkOf(link, to, _links.ContainsKey);
                _links[copy] = link with { Id = copy, Equipment = link.Equipment with { Endpoint = to } };
            }
        }

        return new CopyEndpoint(id, to, name, default);
    }

    private CopyScenario Copy(Id<Scenario> id, Id<Scenario> to, string name)
    {
        if (_nodes.TryGetValue(id, out var nodes) && _nodes.TryAdd(to, new(nodes)))
        {
            foreach (var note in _notes.Where(note => note.Key.Scenario == id).ToList())
            {
                _notes[(to, note.Key.Note)] = note.Value;
            }
        }

        return new CopyScenario(id, to, name);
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
