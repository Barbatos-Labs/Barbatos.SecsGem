// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Domain.Customers;

/// <summary>Shows a project as a customer has it.</summary>
public static class CustomerView
{
    /// <summary>Makes a project of its own of what all have and what is different for one.</summary>
    /// <returns>A project like any other. No customer is in it, so that nothing in it says who the others are.</returns>
    public static SimulationProject For(this SimulationProject project, CustomerProfile customer, NodeCatalog catalog) => project with
    {
        Endpoints = project.Endpoints.Map(endpoint => customer.For(endpoint.Id).ApplyTo(endpoint)),
        Links = project.Links.Map(link => customer.For(link.Id).ApplyTo(link)),
        Scenarios = customer.IsEmpty ? project.Scenarios : project.Scenarios.Map(scenario => Of(scenario, customer, catalog)),
        Customers = [],
    };

    /// <summary>Shows one step as a customer has it.</summary>
    public static Node For(this Node node, Scenario scenario, CustomerProfile customer, NodeCatalog catalog)
        => customer.For(scenario.Id, node.Id).ApplyTo(node.WithNumbers(scenario, customer, catalog));

    /// <summary>Puts the numbers of a customer into a step, and nothing else that is different.</summary>
    public static Node WithNumbers(this Node node, Scenario scenario, CustomerProfile customer, NodeCatalog catalog)
        => scenario.MachineOf(node) is { } machine ? customer.For(machine).Numbers.Apply(node, catalog.Find(node.Type)) : node;

    private static Scenario Of(Scenario scenario, CustomerProfile customer, NodeCatalog catalog)
    {
        var seen = scenario with { Nodes = scenario.Nodes.Map(node => node.For(scenario, customer, catalog)) };

        // The ports of a step may come from its fields. An edge at one that the customer does not have is not there.
        return customer.Nodes.Where(change => change.Scenario == scenario.Id && change.Fields.Count > 0)
            .Aggregate(seen, (current, change) => current.FindNode(change.Node) is { } node ? current.ReplaceNode(node, catalog) : current);
    }
}
