// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A factory with many machines that are asked again and again, to see what a computer can still show.</summary>
public static class LargeFactorySample
{
    // Three questions at once on each link. One would be on its way alone, because its answer waits for it.
    private const int QuestionsAtOnce = 3;

    /// <summary>Makes it. The scenario goes on until somebody stops it.</summary>
    /// <param name="machines">How many machines there are.</param>
    public static SimulationProject Make(int machines)
    {
        var host = new Endpoint { Id = new("mes"), Name = "MES", Role = EndpointRole.Host };
        List<Endpoint> endpoints = [host];
        List<Link> links = [];
        List<Node> nodes = [];
        List<Edge> edges = [];

        for (var number = 1; number <= machines; number++)
        {
            var id = $"m-{number:00}";
            endpoints.Add(new Endpoint
            {
                Id = new(id),
                Name = $"TOOL-{number:00}",
                Role = EndpointRole.Equipment,
                Archetype = Enum.GetValues<EndpointArchetype>()[number % Enum.GetValues<EndpointArchetype>().Length],
                Definition = new() { Model = "TOOL", Revision = "1", Variables = [new() { Id = 1, Name = "Pressure", Format = ItemFormat.F4, Value = 12.5m }] },
            });
            links.Add(new Link
            {
                Id = new($"mes-{id}"),
                Host = new LinkEnd { Endpoint = host.Id, DeviceId = 1, Mode = ConnectionMode.Active },
                Equipment = new LinkEnd { Endpoint = new(id), DeviceId = 1, Mode = ConnectionMode.Passive },
                Delay = TimeSpan.FromMilliseconds(20),
            });
            Ask(id);
        }

        var project = new SimulationProject
        {
            Id = Guid.NewGuid(),
            Name = "Large factory",
            Endpoints = [.. endpoints],
            Links = [.. links],

            // What is run is a scenario of two nodes. The hundreds that ask are in the other one, which nobody has to look at.
            Scenarios =
            [
                new Scenario
                {
                    Id = new("all"),
                    Name = "Everything",
                    Nodes = [Step("start", "flow.start"), Step("ask", "flow.scenario", null, ("scenario", "ask"))],
                    Edges = [Join("start", "next", "ask")],
                },
                new Scenario { Id = new("ask"), Name = "Ask", Nodes = [.. nodes], Edges = [.. edges] },
            ],
        };

        var places = FloorPlan.Arrange(project).ToDictionary(endpoint => endpoint.Id);
        return project with { Endpoints = [.. project.Endpoints.Select(endpoint => places.GetValueOrDefault(endpoint.Id, endpoint))] };

        void Ask(string id)
        {
            nodes.AddRange(
            [
                Step($"{id}-start", "flow.start"),
                Step($"{id}-connect", "link.connect", id),
                Step($"{id}-hello", "host.establish-communications", id),
                Step($"{id}-fork", "flow.fork", null, ("branches", QuestionsAtOnce)),
            ]);
            edges.AddRange(
            [
                Join($"{id}-start", "next", $"{id}-connect"),
                Join($"{id}-connect", "selected", $"{id}-hello"),
                Join($"{id}-hello", "done", $"{id}-fork"),
            ]);

            for (var branch = 1; branch <= QuestionsAtOnce; branch++)
            {
                nodes.AddRange(
                [
                    Step($"{id}-loop-{branch}", "flow.loop", null, ("count", 100_000)),
                    Step($"{id}-read-{branch}", "host.read-status", id),
                    Step($"{id}-pause-{branch}", "flow.delay", null, ("seconds", 1.5m)),
                ]);
                edges.AddRange(
                [
                    Join($"{id}-fork", $"branch-{branch}", $"{id}-loop-{branch}"),
                    Join($"{id}-loop-{branch}", "body", $"{id}-read-{branch}"),
                    Join($"{id}-read-{branch}", "done", $"{id}-pause-{branch}"),
                ]);
            }
        }
    }

    private static Node Step(string id, string type, string? endpoint = null, params ReadOnlySpan<(string Name, ParameterValue Value)> fields)
    {
        List<Field> values = [];

        foreach (var (name, value) in fields)
        {
            values.Add(new Field(name, value));
        }

        return new Node { Id = new(id), Type = type, Endpoint = endpoint is null ? null : new Id<Endpoint>(endpoint), Parameters = [.. values] };
    }

    private static Edge Join(string from, string port, string to) => new(new PortRef(new(from), port), new PortRef(new(to), "in"));
}
