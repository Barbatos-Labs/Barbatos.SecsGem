// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Makes one change to a project, or says why it cannot be made.</summary>
/// <remarks>
/// What is refused here is what would leave a project that points at nothing. What only cannot run yet, such
/// as a machine with two links, is the validator's: somebody in the middle of the work passes through it.
/// </remarks>
internal static class ProjectEditor
{
    /// <summary>Makes one change.</summary>
    public static EditStep Apply(SimulationProject project, ProjectEdit edit, NodeCatalog catalog) => edit switch
    {
        RenameProject rename => WithName(rename.Name, () => project with { Name = rename.Name }),

        AddEndpoint add => Add(project.Endpoints, add.Endpoint, endpoint => endpoint.Id, "endpoint", IssueLocation.Project)
            ?? WithName(add.Endpoint.Name, () => project with { Endpoints = project.Endpoints.Add(Tidy(add.Endpoint)) }),
        CopyEndpoint copy => Copy(project, copy),
        ChangeEndpoint change => project.FindEndpoint(change.Endpoint.Id) is null
            ? NotFound("endpoint", change.Endpoint.Id.Value)
            : WithName(change.Endpoint.Name, () => project with
            {
                Endpoints = project.Endpoints.Map(endpoint => endpoint.Id == change.Endpoint.Id ? Tidy(change.Endpoint) : endpoint),
            }),
        RemoveEndpoint remove => project.FindEndpoint(remove.Endpoint) is null
            ? NotFound("endpoint", remove.Endpoint.Value)
            : project.RemoveEndpoint(remove.Endpoint),

        AddLink add => Add(project.Links, add.Link, link => link.Id, "link", IssueLocation.Project)
            ?? WithEnds(project, add.Link, () => project with { Links = project.Links.Add(add.Link) }),
        ChangeLink change => project.FindLink(change.Link.Id) is null
            ? NotFound("link", change.Link.Id.Value)
            : WithEnds(project, change.Link, () => project with { Links = project.Links.Map(link => link.Id == change.Link.Id ? change.Link : link) }),
        RemoveLink remove => project.FindLink(remove.Link) is null
            ? NotFound("link", remove.Link.Value)
            : project with
            {
                Links = project.Links.RemoveAll(link => link.Id == remove.Link),
                Customers = project.Customers.Map(customer => customer with { Links = customer.Links.RemoveAll(change => change.Link == remove.Link) }),
            },

        AddScenario add => AddScenario(project, add),
        CopyScenario copy => Copy(project, copy),
        RemoveScenario remove => InScenario(project, remove.Scenario, _ => project with
        {
            Scenarios = project.Scenarios.RemoveAll(scenario => scenario.Id == remove.Scenario),
            Customers = project.Customers.Map(customer => customer with { Nodes = customer.Nodes.RemoveAll(change => change.Scenario == remove.Scenario) }),
        }),
        RenameScenario rename => Change(project, rename.Scenario, scenario => SimulationProject.IsName(rename.Name)
            ? scenario with { Name = rename.Name }
            : BadName(rename.Name)),
        SetVariables set => Change(project, set.Scenario, scenario => SetVariables(scenario, set.Variables)),

        AddNode add => Change(project, add.Scenario, scenario => AddNode(project, scenario, add.Node, catalog)),
        ChangeNode change => Change(project, change.Scenario, scenario => ChangeNode(project, scenario, change.Node, catalog)),
        MoveNodes move => Change(project, move.Scenario, scenario => MoveNodes(scenario, move.Moves)),
        RemoveNodes remove => InScenario(project, remove.Scenario, scenario => Missing(scenario, remove.Nodes) is { } missing
            ? missing
            : project.ReplaceScenario(scenario.RemoveNodes(remove.Nodes.ToHashSet())) with
            {
                Customers = project.Customers.Map(customer => customer with
                {
                    Nodes = customer.Nodes.RemoveAll(change => change.Scenario == remove.Scenario && remove.Nodes.Contains(change.Node)),
                }),
            }),
        Connect connect => Change(project, connect.Scenario, scenario => scenario.WhyNotJoin(connect.Edge, catalog) is { } reason
            ? reason
            : scenario with { Edges = scenario.Edges.Add(connect.Edge) }),
        Disconnect disconnect => Change(project, disconnect.Scenario, scenario => scenario.Edges.Contains(disconnect.Edge)
            ? scenario with { Edges = scenario.Edges.RemoveAll(edge => edge == disconnect.Edge) }
            : IssueKinds.NotFound.At(new IssueLocation { Scenario = scenario.Id }, ("what", $"edge {disconnect.Edge}"))),
        PutGroup put => Change(project, put.Scenario, scenario => PutGroup(scenario, put.Group)),
        RemoveGroup remove => Change(project, remove.Scenario, scenario => scenario.Groups.Find(group => group.Id == remove.Group) is null
            ? IssueKinds.NotFound.At(new IssueLocation { Scenario = scenario.Id }, ("what", $"group {remove.Group}"))
            : scenario with { Groups = scenario.Groups.RemoveAll(group => group.Id == remove.Group) }),

        PutNote put => Change(project, put.Scenario, scenario => PutNote(scenario, put.Note)),
        RemoveNote remove => Change(project, remove.Scenario, scenario => scenario.Notes.Find(note => note.Id == remove.Note) is null
            ? IssueKinds.NotFound.At(new IssueLocation { Scenario = scenario.Id }, ("what", $"note {remove.Note}"))
            : scenario with { Notes = scenario.Notes.RemoveAll(note => note.Id == remove.Note) }),

        PutMessage { Message.Id.Value.Length: 0 } => NoIdentifier<MessageTemplate>("message template", IssueLocation.Project),
        PutMessage put => project.FindMessage(put.Message.Id) is null
            ? project with { Messages = project.Messages.Add(put.Message) }
            : project with { Messages = project.Messages.Map(message => message.Id == put.Message.Id ? put.Message : message) },
        RenameMessage rename => Rename(project, rename, catalog),
        RemoveMessage remove => project.FindMessage(remove.Message) is null
            ? NotFound("message template", remove.Message.Value)
            : project with { Messages = project.Messages.RemoveAll(message => message.Id == remove.Message) },

        PutProduct put => Put(project, put.Product),
        RemoveProduct remove => project.FindProduct(remove.Product) is null
            ? NotFound("product", remove.Product.Value)
            : project with { Products = project.Products.RemoveAll(product => product.Id == remove.Product) },
        SetPlan set => project with { Plan = set.Plan },

        AddCustomer add => Add(project.Customers, add.Customer, customer => customer.Id, "customer", IssueLocation.Project)
            ?? WithName(add.Customer.Name, () => project with { Customers = project.Customers.Add(add.Customer) }),
        RenameCustomer rename => project.FindCustomer(rename.Customer) is not { } known
            ? NotFound("customer", rename.Customer.Value)
            : WithName(rename.Name, () => project.ReplaceCustomer(known with { Name = rename.Name })),
        ChangeCustomer change => project.FindCustomer(change.Customer.Id) is null
            ? NotFound("customer", change.Customer.Id.Value)
            : WithName(change.Customer.Name, () => project.ReplaceCustomer(change.Customer)),
        RemoveCustomer remove => project.FindCustomer(remove.Customer) is null
            ? NotFound("customer", remove.Customer.Value)
            : project with { Customers = project.Customers.RemoveAll(customer => customer.Id == remove.Customer) },

        _ => throw new ArgumentOutOfRangeException(nameof(edit), edit, "Nobody wrote what this change does."),
    };

    /// <summary>A step finds a message by its name. So does what a customer has in a step in another way.</summary>
    private static EditStep Rename(SimulationProject project, RenameMessage rename, NodeCatalog catalog)
    {
        if (rename.To == default)
        {
            return NoIdentifier<MessageTemplate>("message template", IssueLocation.Project);
        }

        if (project.FindMessage(rename.Message) is null)
        {
            return NotFound("message template", rename.Message.Value);
        }

        if (rename.To != rename.Message && project.FindMessage(rename.To) is not null)
        {
            return IssueKinds.Exists.At(IssueLocation.Project, ("what", $"message template {rename.To}"));
        }

        return project with
        {
            Messages = project.Messages.Map(message => message.Id == rename.Message ? message with { Id = rename.To } : message),
            Scenarios = project.Scenarios.Map(scenario => scenario with
            {
                Nodes = scenario.Nodes.Map(node => node with { Parameters = node.Parameters.Map(field => Speaks(node, field.Name, field.Value) ? field with { Value = rename.To.Value } : field) }),
            }),
            Customers = project.Customers.Map(customer => customer with
            {
                Nodes = customer.Nodes.Map(change => project.FindScenario(change.Scenario)?.FindNode(change.Node) is { } node
                    ? change with { Fields = change.Fields.Map(field => Speaks(node, field.Name, field.Value) ? field with { Value = rename.To.Value } : field) }
                    : change),
            }),
        };

        bool Speaks(Node node, string name, ParameterValue? value)
            => value == rename.Message.Value && catalog.Find(node.Type)?.Parameters.Find(parameter => parameter.Name == name) is { Kind: ParameterKind.MessageTemplate };
    }

    private static EditStep Put(SimulationProject project, Product product)
    {
        if (product.Id.Value.Length == 0)
        {
            return NoIdentifier<Product>("product", IssueLocation.Project);
        }

        if (product.Route.Select(step => step.Name).Concat(product.Route.SelectMany(step => step.Materials).Select(material => material.Name)).FirstOrDefault(name => !SimulationProject.IsName(name)) is { } bad)
        {
            return BadName(bad);
        }

        if (product.Route.SelectMany(step => step.Machines).Where(machine => project.FindEndpoint(machine) is not { Role: EndpointRole.Equipment }).ToArray() is [var machine, ..])
        {
            return NotFound("machine", machine.Value);
        }

        if (product.Route.SelectMany(step => new[] { step.Preparation, step.Scenario }).OfType<Id<Scenario>>().Where(scenario => project.FindScenario(scenario) is null).ToArray() is [var scenario, ..])
        {
            return NotFound("scenario", scenario.Value);
        }

        // A machine is there once, and a file that says it twice is not read.
        product = product with { Route = product.Route.Map(step => step with { Machines = step.Machines.Distinct().ToValueList() }) };

        return WithName(product.Name, () => project with
        {
            Products = project.FindProduct(product.Id) is null ? project.Products.Add(product) : project.Products.Map(other => other.Id == product.Id ? product : other),
        });
    }

    private static EditStep AddScenario(SimulationProject project, AddScenario add)
    {
        if (add.Scenario == default)
        {
            return NoIdentifier<Scenario>("scenario", IssueLocation.Project);
        }

        return project.FindScenario(add.Scenario) is not null
            ? IssueKinds.Exists.At(IssueLocation.Project, ("what", $"scenario {add.Scenario}"))
            : WithName(add.Name, () => project with { Scenarios = project.Scenarios.Add(new Scenario { Id = add.Scenario, Name = add.Name }) });
    }

    private static EditStep Copy(SimulationProject project, CopyScenario copy)
    {
        if (project.FindScenario(copy.Scenario) is not { } scenario)
        {
            return NotFound("scenario", copy.Scenario.Value);
        }

        var step = AddScenario(project, new AddScenario(copy.To, copy.Name));

        return step.Project is not { } added ? step : added.ReplaceScenario(scenario with { Id = copy.To, Name = copy.Name }) with
        {
            Customers = project.Customers.Map(customer => customer with
            {
                Nodes = [.. customer.Nodes, .. customer.Nodes.Where(change => change.Scenario == copy.Scenario).Select(change => change with { Scenario = copy.To })],
            }),
        };
    }

    private static EditStep Copy(SimulationProject project, CopyEndpoint copy)
    {
        if (project.FindEndpoint(copy.Endpoint) is not { } endpoint)
        {
            return NotFound("endpoint", copy.Endpoint.Value);
        }

        var step = Apply(project, new AddEndpoint(endpoint with { Id = copy.To, Name = copy.Name, Placement = copy.Placement }), StandardNodes.Catalog);

        if (step.Project is not { } added)
        {
            return step;
        }

        added = added with
        {
            Customers = added.Customers.Map(customer => customer.With(customer.For(copy.Endpoint) with { Endpoint = copy.To })),

            // Another bonder is there because one is not enough, so the lots go to it too.
            Products = added.Products.Map(product => product with
            {
                Route = product.Route.Map(step => step.Machines.Contains(copy.Endpoint) ? step with { Machines = step.Machines.Add(copy.To) } : step),
            }),
        };

        foreach (var link in project.Links.Where(link => link.Equipment.Endpoint == copy.Endpoint))
        {
            var id = CopyEndpoint.LinkOf(link, copy.To, id => added.FindLink(id) is not null);
            added = added with { Links = added.Links.Add(link with { Id = id, Equipment = link.Equipment with { Endpoint = copy.To }, Transport = AtAFreePort(added, link.Transport)! }) };

            foreach (var customer in project.Customers.Where(customer => !customer.For(link.Id).IsEmpty))
            {
                var change = customer.For(link.Id);
                added = added.ReplaceCustomer(added.FindCustomer(customer.Id)!.With(change with { Link = id, Transport = AtAFreePort(added, change.Transport) }));
            }
        }

        return added;
    }

    /// <summary>Counts the port up until no link has it, whoever's. What is no TCP has none.</summary>
    private static LinkTransport? AtAFreePort(SimulationProject project, LinkTransport? transport)
    {
        const int Highest = 65535;

        var taken = project.Links.Select(link => link.Transport)
            .Concat(project.Customers.SelectMany(customer => customer.Links, (_, change) => change.Transport))
            .OfType<TcpTransport>()
            .Select(place => place.Port)
            .ToHashSet();

        while (transport is TcpTransport { Port: < Highest } place && taken.Contains(place.Port))
        {
            transport = place with { Port = place.Port + 1 };
        }

        return transport;
    }

    private static ScenarioStep SetVariables(Scenario scenario, ValueList<ScenarioVariable> variables)
    {
        var where = new IssueLocation { Scenario = scenario.Id };
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var variable in variables)
        {
            if (!SimulationProject.IsName(variable.Name))
            {
                return BadName(variable.Name);
            }

            if (!names.Add(variable.Name))
            {
                return IssueKinds.SameVariable.At(where, ("name", variable.Name));
            }
        }

        return scenario with { Variables = variables };
    }

    private static ScenarioStep AddNode(SimulationProject project, Scenario scenario, Node node, NodeCatalog catalog)
    {
        var where = new IssueLocation { Scenario = scenario.Id, Node = node.Id };

        if (node.Id == default)
        {
            return NoIdentifier<Node>("node", new IssueLocation { Scenario = scenario.Id });
        }

        if (scenario.FindNode(node.Id) is not null)
        {
            return IssueKinds.Exists.At(where, ("what", $"node {node.Id}"));
        }

        if (catalog.Find(node.Type) is null)
        {
            return IssueKinds.CannotMake.At(where, ("type", node.Type));
        }

        return NoMachine(project, node) is { } missing ? missing : scenario with { Nodes = scenario.Nodes.Add(node) };
    }

    private static ScenarioStep ChangeNode(SimulationProject project, Scenario scenario, Node node, NodeCatalog catalog)
    {
        var where = new IssueLocation { Scenario = scenario.Id, Node = node.Id };

        if (scenario.FindNode(node.Id) is not { } before)
        {
            return IssueKinds.NotFound.At(new IssueLocation { Scenario = scenario.Id }, ("what", $"node {node.Id}"));
        }

        if (before.Type != node.Type)
        {
            return IssueKinds.TypeChanged.At(where);
        }

        return NoMachine(project, node) is { } missing ? missing : scenario.ReplaceNode(node, catalog);
    }

    private static ScenarioStep MoveNodes(Scenario scenario, ValueList<NodeMove> moves)
    {
        if (Missing(scenario, moves.Select(move => move.Node)) is { } missing)
        {
            return missing;
        }

        // The last word counts, if a node is in there twice.
        var places = new Dictionary<Id<Node>, CanvasPoint>();

        foreach (var move in moves)
        {
            places[move.Node] = move.To;
        }

        return scenario with
        {
            Nodes = scenario.Nodes.Map(node => places.TryGetValue(node.Id, out var place) ? node with { Position = place } : node),
            Notes = scenario.Notes.Map(note => note.Node is { } about && places.TryGetValue(about, out var place) && scenario.FindNode(about) is { } node
                ? note with { Position = new CanvasPoint(note.Position.X + place.X - node.Position.X, note.Position.Y + place.Y - node.Position.Y) }
                : note),
        };
    }

    private static ScenarioStep PutNote(Scenario scenario, Note note)
    {
        if (note.Id == default)
        {
            return NoIdentifier<Note>("note", new IssueLocation { Scenario = scenario.Id });
        }

        if (note.Node is { } about && Missing(scenario, [about]) is { } missing)
        {
            return missing;
        }

        return scenario with
        {
            Notes = scenario.Notes.Find(other => other.Id == note.Id) is null ? scenario.Notes.Add(note) : scenario.Notes.Map(other => other.Id == note.Id ? note : other),
        };
    }

    private static ScenarioStep PutGroup(Scenario scenario, NodeGroup group)
    {
        if (group.Id == default)
        {
            return NoIdentifier<NodeGroup>("group", new IssueLocation { Scenario = scenario.Id });
        }

        if (!SimulationProject.IsName(group.Title))
        {
            return BadName(group.Title);
        }

        if (Missing(scenario, group.Nodes) is { } missing)
        {
            return missing;
        }

        group = group with { Nodes = group.Nodes.Distinct().ToValueList() };

        // A node is in one group at most.
        scenario = scenario.Ungrouped(group.Nodes.ToHashSet(), butOf: group.Id);

        return scenario with
        {
            Groups = scenario.Groups.Find(other => other.Id == group.Id) is null ? scenario.Groups.Add(group) : scenario.Groups.Map(other => other.Id == group.Id ? group : other),
        };
    }

    /// <summary>A host has no definition, whatever it had before it was one.</summary>
    internal static Endpoint Tidy(Endpoint endpoint)
        => endpoint.Role == EndpointRole.Host ? endpoint with { Definition = EquipmentDefinition.Empty } : endpoint;

    private static EditStep? Add<T, TOwner>(ValueList<T> items, T item, Func<T, Id<TOwner>> id, string what, IssueLocation where)
    {
        if (id(item) == default)
        {
            return NoIdentifier<TOwner>(what, where);
        }

        return items.Any(existing => id(existing) == id(item)) ? IssueKinds.Exists.At(where, ("what", $"{what} {id(item)}")) : (EditStep?)null;
    }

    private static EditStep WithName(string name, Func<SimulationProject> change)
        => SimulationProject.IsName(name) ? change() : BadName(name);

    private static EditStep WithEnds(SimulationProject project, Link link, Func<SimulationProject> change)
    {
        foreach (var end in new[] { link.Host, link.Equipment })
        {
            if (project.FindEndpoint(end.Endpoint) is null)
            {
                return NotFound("endpoint", end.Endpoint.Value);
            }
        }

        return change();
    }

    private static EditStep InScenario(SimulationProject project, Id<Scenario> id, Func<Scenario, EditStep> change)
        => project.FindScenario(id) is { } scenario ? change(scenario) : NotFound("scenario", id.Value);

    private static EditStep Change(SimulationProject project, Id<Scenario> id, Func<Scenario, ScenarioStep> change)
        => InScenario(project, id, scenario =>
        {
            var step = change(scenario);
            return step.Scenario is { } changed ? project.ReplaceScenario(changed) : step.Refusal!;
        });

    private static Issue? Missing(Scenario scenario, IEnumerable<Id<Node>> nodes)
    {
        var known = scenario.Nodes.Select(node => node.Id).ToHashSet();

        foreach (var node in nodes)
        {
            if (!known.Contains(node))
            {
                return IssueKinds.NotFound.At(new IssueLocation { Scenario = scenario.Id }, ("what", $"node {node}"));
            }
        }

        return null;
    }

    private static Issue? NoMachine(SimulationProject project, Node node)
        => node.Endpoint is { } endpoint && project.FindEndpoint(endpoint) is null ? NotFound("endpoint", endpoint.Value) : null;

    private static Issue NotFound(string what, string id) => IssueKinds.NotFound.At(IssueLocation.Project, ("what", $"{what} {id}"));

    private static Issue BadName(string? name) => IssueKinds.BadName.At(IssueLocation.Project, ("name", name ?? string.Empty));

    private static Issue NoIdentifier<TOwner>(string what, IssueLocation where)
        => IssueKinds.NoIdentifier.At(where, ("what", what), ("rule", Id<TOwner>.Rule));

    /// <summary>A scenario after a change, or why there is none.</summary>
    private readonly record struct ScenarioStep(Scenario? Scenario, Issue? Refusal)
    {
        public static implicit operator ScenarioStep(Scenario scenario) => new(scenario, null);

        public static implicit operator ScenarioStep(Issue refusal) => new(null, refusal);
    }
}

/// <summary>A project after a change, or why there is none.</summary>
internal readonly record struct EditStep(SimulationProject? Project, Issue? Refusal)
{
    public static implicit operator EditStep(SimulationProject project) => new(project, null);

    public static implicit operator EditStep(Issue refusal) => new(null, refusal);
}
