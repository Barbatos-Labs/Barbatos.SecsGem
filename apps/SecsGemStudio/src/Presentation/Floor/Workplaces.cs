// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>Which machine is at work while a step waits.</summary>
/// <remarks>
/// A delay belongs to nobody in the project. Drawn after what a machine does, it is the time that the machine takes, and
/// after what the host does it is not. So the way is followed back to whoever acted last.
/// </remarks>
internal sealed class Workplaces(NodeCatalog catalog)
{
    private readonly Dictionary<NodeRef, Id<Endpoint>?> _known = [];
    private readonly Dictionary<Id<Endpoint>, (NodeRef Node, Wait Wait)> _busy = [];

    /// <summary>Gets a value indicating whether nobody is at work.</summary>
    public bool IsIdle => _busy.Count == 0;

    /// <summary>Forgets everybody.</summary>
    public void Clear()
    {
        _known.Clear();
        _busy.Clear();
    }

    /// <summary>Gives how long somebody is at work, or null if they are not.</summary>
    public Wait? Of(Id<Endpoint> machine) => _busy.TryGetValue(machine, out var work) ? work.Wait : null;

    /// <summary>Takes note of something that happened.</summary>
    /// <returns>Whether somebody has begun to work, or is done.</returns>
    public bool Note(TraceEvent happened, SimulationProject project)
    {
        switch (happened)
        {
            case NodeWaiting { Until: { } until, Node: { } node } when WhoWorksAt(node, project) is { } machine:
                _busy[machine] = (node, new Wait(happened.At, until));
                return true;

            case NodeFinished { Node: { } node } when WhoWorksAt(node, project) is { } machine && _busy.TryGetValue(machine, out var work) && work.Node == node:
                return _busy.Remove(machine);

            case RunEnded when !IsIdle:
                _busy.Clear();
                return true;

            default:
                return false;
        }
    }

    /// <summary>Finds the machine that is at work while a step waits, or null if that is nobody.</summary>
    public Id<Endpoint>? WhoWorksAt(NodeRef place, SimulationProject project)
    {
        if (!_known.TryGetValue(place, out var machine))
        {
            _known[place] = machine = project.FindScenario(place.Scenario) is { } scenario && scenario.FindNode(place.Node) is { Type: "flow.delay" } node ? Before(scenario, node) : null;
        }

        return machine;
    }

    private Id<Endpoint>? Before(Scenario scenario, Node node)
    {
        HashSet<Id<Node>> seen = [node.Id];
        Queue<Node> way = new([node]);

        while (way.TryDequeue(out var at))
        {
            foreach (var edge in scenario.Edges.Where(edge => edge.To.Node == at.Id && edge.To.Port == "in"))
            {
                if (!seen.Add(edge.From.Node) || scenario.FindNode(edge.From.Node) is not { } before)
                {
                    continue;
                }

                switch (catalog.Find(before.Type)?.Category)
                {
                    case "equipment":
                        return scenario.MachineOf(before);

                    case "flow" or "check" or "data":
                        way.Enqueue(before);
                        break;
                }
            }
        }

        return null;
    }
}
