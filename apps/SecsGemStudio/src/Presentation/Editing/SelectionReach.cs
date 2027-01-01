// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Editing;

/// <summary>Who has to do with what is selected, so that the list and the floor show the same.</summary>
/// <param name="Endpoints">The hosts and the machines.</param>
/// <param name="Link">The link, or null.</param>
internal sealed record SelectionReach(IReadOnlySet<Id<Endpoint>> Endpoints, Id<Link>? Link)
{
    /// <summary>Finds them.</summary>
    public static SelectionReach Of(Selected? selected, SimulationProject? project) => selected switch
    {
        SelectedEndpoint one => new(new HashSet<Id<Endpoint>> { one.Endpoint }, null),
        SelectedLink one => new(new HashSet<Id<Endpoint>>(), one.Link),
        SelectedNodes nodes => new(MachinesOf(project, nodes.Scenario, nodes.Nodes), null),
        SelectedGroup one => new(MachinesOf(project, one.Scenario, project?.FindScenario(one.Scenario)?.Groups.Find(group => group.Id == one.Group)?.Nodes ?? []), null),
        SelectedEvent { Link: { } link } => new(new HashSet<Id<Endpoint>>(), link),
        SelectedEvent { Scenario: { } scenario, Node: { } node } => new(MachinesOf(project, scenario, [node]), null),
        _ => new(new HashSet<Id<Endpoint>>(), null),
    };

    private static HashSet<Id<Endpoint>> MachinesOf(SimulationProject? project, Id<Scenario> id, ValueList<Id<Node>> nodes)
        => project?.FindScenario(id) is { } scenario ? [.. nodes.Select(scenario.FindNode).OfType<Node>().Select(scenario.MachineOf).OfType<Id<Endpoint>>()] : [];
}
