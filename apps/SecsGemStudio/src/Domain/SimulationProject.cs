// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>A factory, or a part of one: who is in it, what joins them, and what happens between them.</summary>
/// <remarks>
/// It never changes. A change makes another one that shares what stayed the same, which is what makes taking
/// a step back exact, lets a run keep the project it began with, and lets any thread read it.
/// </remarks>
public sealed record SimulationProject
{
    /// <summary>Gets what tells it from every other project, whatever its folder is called.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets what people call it.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the hosts and the machines.</summary>
    public ValueList<Endpoint> Endpoints { get; init; } = [];

    /// <summary>Gets what joins them.</summary>
    public ValueList<Link> Links { get; init; } = [];

    /// <summary>Gets the scenarios, in the order of their identifiers.</summary>
    /// <remarks>Each is a file of its own, and a folder has no other order.</remarks>
    public ValueList<Scenario> Scenarios { get; init => field = InOrder(value, scenario => scenario.Id); } = [];

    /// <summary>Gets the messages somebody wrote down, in the order of their identifiers.</summary>
    public ValueList<MessageTemplate> Messages { get; init => field = InOrder(value, message => message.Id); } = [];

    /// <summary>Gets what is different for which customer, in the order of their identifiers.</summary>
    public ValueList<CustomerProfile> Customers { get; init => field = InOrder(value, customer => customer.Id); } = [];

    /// <summary>Gets what the factory makes and how, in the order of their identifiers.</summary>
    public ValueList<Product> Products { get; init => field = InOrder(value, product => product.Id); } = [];

    /// <summary>Gets how the factory is kept busy.</summary>
    public ProductionPlan Plan { get; init; } = new();

    /// <summary>Asks whether a text can be shown as the name of something.</summary>
    public static bool IsName(string? name)
        => name is { Length: > 0 and <= 120 } && !name.Any(char.IsControl) && !char.IsWhiteSpace(name[0]) && !char.IsWhiteSpace(name[^1]);

    /// <summary>Looks for a host or a machine.</summary>
    public Endpoint? FindEndpoint(Id<Endpoint> id) => Endpoints.Find(endpoint => endpoint.Id == id);

    /// <summary>Looks for a link.</summary>
    public Link? FindLink(Id<Link> id) => Links.Find(link => link.Id == id);

    /// <summary>Looks for a scenario.</summary>
    public Scenario? FindScenario(Id<Scenario> id) => Scenarios.Find(scenario => scenario.Id == id);

    /// <summary>Looks for a message.</summary>
    public MessageTemplate? FindMessage(Id<MessageTemplate> id) => Messages.Find(message => message.Id == id);

    /// <summary>Looks for a customer.</summary>
    public CustomerProfile? FindCustomer(Id<CustomerProfile> id) => Customers.Find(customer => customer.Id == id);

    /// <summary>Looks for a product.</summary>
    public Product? FindProduct(Id<Product> id) => Products.Find(product => product.Id == id);

    /// <summary>Gets a scenario and those that it runs, however deep, each of them once.</summary>
    /// <param name="first">The scenario.</param>
    public IEnumerable<Scenario> ScenariosFrom(Id<Scenario> first)
    {
        var seen = new HashSet<Id<Scenario>>();
        var left = new Stack<Id<Scenario>>([first]);

        while (left.TryPop(out var id))
        {
            if (!seen.Add(id) || FindScenario(id) is not { } scenario)
            {
                continue;
            }

            yield return scenario;

            foreach (var node in scenario.Nodes)
            {
                if (node is { IsDisabled: false, Type: "flow.scenario" }
                    && node["scenario"] is TextValue name
                    && Id<Scenario>.TryParse(name.Text, out var inner))
                {
                    left.Push(inner);
                }
            }
        }
    }

    /// <summary>Gets all that the machines of the line go through, each scenario once.</summary>
    public IEnumerable<Scenario> ScenariosOfLine() => Steps()
        .SelectMany(step => new[] { step.Preparation, step.Scenario })
        .OfType<Id<Scenario>>()
        .Distinct()
        .SelectMany(ScenariosFrom)
        .DistinctBy(scenario => scenario.Id);

    /// <summary>Gets the machines that go through a scenario because of a route, whether they begin with it or not.</summary>
    /// <remarks>A node in it that names no machine is about each of these.</remarks>
    public IEnumerable<Id<Endpoint>> MachinesOf(Id<Scenario> scenario)
        => Steps().Where(step => Leads(step.Preparation, scenario) || Leads(step.Scenario, scenario)).SelectMany(step => step.Machines).Distinct();

    /// <summary>Finds the machine whose events, alarms and commands a node speaks of.</summary>
    /// <remarks>Where a route says which machine it is, that is the first of those that it brings. They are of one kind, or one scenario could not be for all of them.</remarks>
    /// <param name="scenario">The scenario that the node is in.</param>
    /// <param name="node">The node.</param>
    /// <returns>The machine, or null if the node is about none.</returns>
    public Endpoint? DescriberOf(Scenario scenario, Node node)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return scenario.MachineOf(node) is { } own ? FindEndpoint(own) : MachinesOf(scenario.Id).Select(FindEndpoint).FirstOrDefault(machine => machine is not null);
    }

    /// <summary>Asks whether a scenario is gone through for a lot, and not only before the first.</summary>
    public bool IsForLots(Id<Scenario> scenario) => Steps().Any(step => Leads(step.Scenario, scenario));

    /// <summary>Asks whether a step of a route leads to a scenario.</summary>
    /// <param name="first">What the step begins with, or nothing.</param>
    /// <param name="scenario">The scenario.</param>
    public bool Leads(Id<Scenario>? first, Id<Scenario> scenario) => first is { } id && (id == scenario || ScenariosFrom(id).Any(found => found.Id == scenario));

    /// <summary>Finds the links to the machines that a scenario and those inside it are about.</summary>
    /// <param name="first">The scenario, or nothing for the line.</param>
    public IEnumerable<Link> LinksFrom(Id<Scenario>? first)
    {
        var scenarios = first is { } id ? ScenariosFrom(id) : ScenariosOfLine();
        var machines = scenarios.SelectMany(scenario => scenario.Nodes).Select(node => node.Endpoint).ToHashSet();
        machines.UnionWith((first is { } one ? MachinesOf(one) : Steps().SelectMany(step => step.Machines)).Select(machine => (Id<Endpoint>?)machine));
        return Links.Where(link => machines.Contains(link.Equipment.Endpoint));
    }

    /// <summary>Asks whether a scenario, or one inside it, has to do with somebody outside Studio.</summary>
    /// <param name="first">The scenario, or nothing for the line.</param>
    public bool LeadsOutside(Id<Scenario>? first) => LinksFrom(first).Any(link => link.IsOutside);

    /// <summary>
    /// Takes a host or a machine out, with its links and with what is different about them for whom. The nodes
    /// about it stay and are about none, and the steps of a route have one less.
    /// </summary>
    public SimulationProject RemoveEndpoint(Id<Endpoint> id) => this with
    {
        Endpoints = Endpoints.RemoveAll(endpoint => endpoint.Id == id),
        Links = Links.RemoveAll(link => link.Joins(id)),
        Scenarios = Scenarios.Map(scenario => scenario with
        {
            Nodes = scenario.Nodes.Map(node => node.Endpoint == id ? node with { Endpoint = null } : node),
        }),
        Customers = Customers.Map(customer => customer with
        {
            Endpoints = customer.Endpoints.RemoveAll(change => change.Endpoint == id),
            Links = customer.Links.RemoveAll(change => FindLink(change.Link)?.Joins(id) == true),
        }),
        Products = Products.Map(product => product with { Route = product.Route.Map(step => step with { Machines = step.Machines.RemoveAll(machine => machine == id) }) }),
    };

    /// <summary>Puts a customer in the place of the one with the same identifier.</summary>
    public SimulationProject ReplaceCustomer(CustomerProfile customer) => this with
    {
        Customers = Customers.Map(existing => existing.Id == customer.Id ? customer : existing),
    };

    /// <summary>Puts a scenario in the place of the one with the same identifier.</summary>
    public SimulationProject ReplaceScenario(Scenario scenario) => this with
    {
        Scenarios = Scenarios.Map(existing => existing.Id == scenario.Id ? scenario : existing),
    };

    private IEnumerable<Operation> Steps() => Products.SelectMany(product => product.Route);

    private static ValueList<T> InOrder<T, TOwner>(ValueList<T> items, Func<T, Id<TOwner>> id)
    {
        for (var index = 1; index < items.Count; index++)
        {
            if (id(items[index - 1]).CompareTo(id(items[index])) > 0)
            {
                return items.OrderBy(id).ToValueList();
            }
        }

        return items;
    }
}
