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
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>Changes that nobody would think of, one after the other.</summary>
/// <remarks>
/// Whatever is accepted can be judged by the validator, saved, read again as the same, and taken back. The
/// number of a case is the seed, so one that fails fails again.
/// </remarks>
public sealed class RandomEditTests
{
    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 16)];

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(Seeds))]
    public async Task WhatIsAcceptedIsSavedReadAndTakenBack(int seed)
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new TemporaryFolder();
        await using var studio = new ServiceCollection().AddStudioEditing().AddStudioPersistence().BuildServiceProvider();
        var session = studio.GetRequiredService<IProjectSession>();
        var bus = studio.GetRequiredService<IProjectCommandBus>();
        var store = studio.GetRequiredService<IProjectStore>();
        var random = new RandomEdits(seed);

        await store.SaveAsync(LotStart.Project, folder.Path, stamp: null, cancellationToken: token);
        var files = folder.Files;
        await session.OpenAsync(folder.Path, token);
        var steps = new List<SimulationProject> { session.Current!.Project };

        for (var count = 0; count < 300; count++)
        {
            var before = session.Current.Project;
            var edits = Enumerable.Range(0, random.Next(1, 3)).Select(_ => random.Edit(before)).ToValueList();

            if (bus.Apply(new EditRequest(edits)).Outcome == EditOutcome.Applied)
            {
                steps.Add(session.Current.Project);
            }

            Assert.Same(steps[^1], session.Current.Project);

            // No change leaves an edge that could not be drawn.
            Assert.DoesNotContain(session.Current.Issues, issue => issue.Kind == IssueKinds.BadEdge);

            if (count % 60 == 59)
            {
                await session.SaveAsync(folder.Path, cancellationToken: token);
                Assert.Equal(steps[^1], (await store.LoadAsync(folder.Path, token)).Project);
            }
        }

        Assert.Contains(steps, project => project.Scenarios.Any(scenario => scenario.Edges.Except(LotStart.Project.Scenarios[0].Edges).Any()));

        foreach (var before in steps.SkipLast(1).Reverse())
        {
            Assert.Same(before, bus.Undo().Project);
        }

        await session.SaveAsync(folder.Path, cancellationToken: token);
        Assert.Equal(files, folder.Files);
    }

    /// <summary>
    /// Whoever changes the project of a customer sees the change that they made and no other, wherever each part of it
    /// went. So the same changes are made to a copy that knows of no customers.
    /// </summary>
    [Theory(Timeout = 60_000)]
    [MemberData(nameof(Seeds))]
    public async Task WhatIsChangedForACustomerIsWhatTheySee(int seed)
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new TemporaryFolder();
        await using var studio = new ServiceCollection().AddStudioEditing().AddStudioPersistence().BuildServiceProvider();
        await using var copy = new ServiceCollection().AddStudioEditing().AddStudioPersistence().BuildServiceProvider();
        var session = studio.GetRequiredService<IProjectSession>();
        var plain = copy.GetRequiredService<IProjectSession>();
        var random = new RandomEdits(seed);
        var (mine, other) = (new Id<CustomerProfile>("mine"), new Id<CustomerProfile>("other"));
        session.New(LotStart.Project with { Customers = [new() { Id = mine, Name = "Mine" }, new() { Id = other, Name = "Other" }] });
        var (made, own) = (0, 0);

        for (var count = 0; count < 300; count++)
        {
            var before = session.Current!;
            var seen = before.For(mine)!.Project;
            var edits = Enumerable.Range(0, random.Next(1, 3)).Select(_ => random.Edit(seen)).ToValueList();
            plain.New(seen);

            var expected = copy.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest(edits));
            var result = studio.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest(edits) { Customer = mine });

            if (result.Outcome == EditOutcome.Refused)
            {
                Assert.True(expected.Outcome == EditOutcome.Refused || result.Refusal!.Kind == IssueKinds.NumberTaken, $"{count}: {result.Refusal}");
                Assert.Same(before, session.Current);
                continue;
            }

            var now = session.Current!;
            var after = now.For(mine)!.Project;
            AssertSame(expected.Project!, after, [.. edits.OfType<ChangeEndpoint>().Select(edit => edit.Endpoint.Id)], $"{count}: {string.Join(", ", edits)}");
            Assert.Equal(after, result.Project);
            made += result.Outcome == EditOutcome.Applied ? 1 : 0;
            own += now.Project.FindCustomer(mine) != before.Project.FindCustomer(mine) ? 1 : 0;

            // Nobody else is asked, and nobody else has anything of their own.
            Assert.True(now.Project.FindCustomer(other)!.IsEmpty);
        }

        Assert.True(made > 20 && own > 0, $"{made} changes, {own} of them for the customer");
        await session.SaveAsync(folder.Path, cancellationToken: token);
        Assert.Equal(session.Current!.Project, (await studio.GetRequiredService<IProjectStore>().LoadAsync(folder.Path, token)).Project);
    }

    /// <summary>Compares them part by part, because nobody finds a difference in two whole projects.</summary>
    /// <param name="expected">What nobody but the customer would have.</param>
    /// <param name="actual">What the customer has.</param>
    /// <param name="renumbered">Machines that may have got other numbers for the customer. The steps about them follow, and no ordinary project does that.</param>
    /// <param name="after">What was done.</param>
    private static void AssertSame(SimulationProject expected, SimulationProject actual, Id<Endpoint>[] renumbered, string after)
    {
        Same(expected.Endpoints, actual.Endpoints);
        Same(expected.Links, actual.Links);

        foreach (var (one, other) in expected.Scenarios.Zip(actual.Scenarios))
        {
            Same(NodesOf(one), NodesOf(other));
            Same(one.Edges, other.Edges);
        }

        Assert.Equal(Whole(expected), Whole(actual));

        SimulationProject Whole(SimulationProject project)
            => project with { Id = actual.Id, Scenarios = project.Scenarios.Map(scenario => scenario with { Nodes = NodesOf(scenario) }) };

        // A field that is the customer's own stands behind the others, and where it stands means nothing.
        ValueList<Node> NodesOf(Scenario scenario) => scenario.Nodes.Map(node => node with
        {
            Parameters = scenario.MachineOf(node) is { } machine && renumbered.Contains(machine)
                ? []
                : node.Parameters.OrderBy(field => field.Name, StringComparer.Ordinal).ToValueList(),
        });

        void Same<T>(ValueList<T> ones, ValueList<T> others)
            => Assert.True(ones == others, $"{after}\n{string.Join('\n', ones.Zip(others).Where(pair => !pair.First!.Equals(pair.Second)))}");
    }

    private sealed class RandomEdits(int seed)
    {
        private static readonly NodeCatalog Catalog = StandardNodes.Catalog;
        private readonly Random _random = new(seed);

        public int Next(int from, int to) => _random.Next(from, to + 1);

        public ProjectEdit Edit(SimulationProject project)
        {
            // Mostly about what is there, and now and then about what is not.
            var scenario = Next(1, 20) == 1 || project.Scenarios.Count == 0 ? Id<Scenario>() : Pick([.. project.Scenarios]).Id;
            var nodes = project.FindScenario(scenario)?.Nodes ?? [];
            var node = nodes.Count == 0 || Next(1, 20) == 1 ? Node() : Pick([.. nodes]);

            // Those whose ports come from their fields are few, and it is about them that a change is hard.
            var special = nodes.Where(existing => Catalog.Find(existing.Type)?.PortsFromFields is not null).ToArray();

            return Next(0, 42) switch
            {
                0 => new RenameProject(Name()),
                1 or 2 => new AddEndpoint(Endpoint()),
                3 => new ChangeEndpoint(Endpoint()),
                4 => new RemoveEndpoint(Id<Endpoint>()),
                5 => new AddLink(Link()),
                6 => new ChangeLink(Link()),
                7 => new RemoveLink(Id<Link>()),
                8 => new AddScenario(Id<Scenario>(), Name()),
                9 => new RenameScenario(scenario, Name()),
                10 => Next(1, 4) == 1 ? new RemoveScenario(scenario) : new SetVariables(scenario, [new("lot", Value())]),
                < 16 => new AddNode(scenario, Node()),
                16 => new ChangeNode(scenario, Node(node)),
                17 => new MoveNodes(scenario, [new(node.Id, new(_random.NextDouble(), -_random.NextDouble()))]),
                18 => new RemoveNodes(scenario, [node.Id]),
                < 24 => Connect(scenario, node, nodes),
                24 => project.FindScenario(scenario) is { Edges: { Count: > 0 } edges } ? new Disconnect(scenario, Pick([.. edges])) : Connect(scenario, node, nodes),
                25 => new PutGroup(scenario, new() { Id = Id<NodeGroup>(), Title = Name(), Nodes = [node.Id], Colour = Pick(Enum.GetValues<CanvasColour>()), IsCollapsed = Next(0, 1) == 0 }),
                < 28 when special.Length > 0 => Connect(scenario, Pick(special), nodes),
                < 30 when special.Length > 0 => new ChangeNode(scenario, Node(Pick(special))),
                < 31 => new PutMessage(new() { Id = Id<MessageTemplate>(), Sml = Pick("", "S1F1 W .\r\n", "\uFEFFS1F1", "é\u2028") }),
                31 => new RemoveMessage(Id<MessageTemplate>()),
                < 34 => new PutNote(scenario, new()
                {
                    Id = Id<Note>(),
                    Text = Pick("", "a\r\n- b", "Ghi chú 🙂", "\u2028"),
                    Colour = Pick(Enum.GetValues<CanvasColour>()),
                    Node = Next(0, 1) == 0 ? node.Id : null,
                    Position = new(_random.NextDouble(), -_random.NextDouble()),
                    Width = 80 + _random.NextDouble(),
                }),
                34 => new RemoveNote(scenario, Id<Note>()),
                35 => new RenameMessage(Id<MessageTemplate>(), Id<MessageTemplate>()),
                36 => new ChangeLink(project.Links.Count == 0 ? Link() : Pick([.. project.Links]) with { Delay = new(_random.NextInt64()) }),
                < 39 => new PutProduct(Product(project)),
                39 => new RemoveProduct(Id<Product>()),
                40 => new SetPlan(new() { Lots = Next(0, 1) == 0 ? null : Next(-1, 9), Seed = Next(int.MinValue, 0), MoveSeconds = (decimal)_random.NextDouble() }),
                41 => new CopyScenario(scenario, Id<Scenario>(), Name()),
                _ => new CopyEndpoint(Id<Endpoint>(), Id<Endpoint>(), Name(), new(Next(-9, 9), Next(-9, 9))),
            };
        }

        /// <summary>Joins a port to one that takes the same, if there is one, so that some of it holds.</summary>
        private Connect Connect(Id<Scenario> scenario, Node from, ValueList<Node> nodes)
        {
            var outputs = Ports(from, PortDirection.Output);
            var output = outputs.Length == 0 ? new PortDefinition("none", PortKind.Flow, PortDirection.Output) : Pick(outputs);
            var inputs = nodes.SelectMany(node => Ports(node, PortDirection.Input)
                .Where(port => port.Kind == output.Kind)
                .Select(port => new PortRef(node.Id, port.Name))).ToArray();

            return new Connect(scenario, new Edge(new(from.Id, output.Name), inputs.Length == 0 ? new(from.Id, "in") : Pick(inputs)));
        }

        private static PortDefinition[] Ports(Node node, PortDirection direction)
            => [.. (Catalog.Find(node.Type)?.PortsOf(node) ?? []).Where(port => port.Direction == direction)];

        private T Pick<T>(params T[] from) => from[_random.Next(from.Length)];

        private Id<T> Id<T>() => new(Pick("a", "b", "a-b", "c", "d1", "e", "f"));

        private string Name() => Pick("x", "Tên máy", "a \"quoted\" one", "</b>", "🙂 😀", " ", "tab\t");

        private ParameterValue Value(int depth = 0) => Next(0, depth > 3 ? 4 : 6) switch
        {
            0 => Pick("", "S1F1", "a\r\nb", "$x", "=", "\u2028\0", "host"),
            1 => new NumberValue(Pick(0m, 1m, 2m, 1.50m, -1m, 256m, decimal.MaxValue, 0.0000000000000000000000000001m)),
            2 => Next(0, 1) == 0,
            3 => new VariableValue(Pick("", "$variable", "lot")),
            4 => 101,
            5 => new ListValue(Enumerable.Range(0, Next(0, 3)).Select(_ => Value(depth + 1)).ToValueList()),
            _ => new GroupValue(new[] { "$variable", "id", "$$", "", "name" }.Where(_ => Next(0, 1) == 0).Select(name => new Field(name, Value(depth + 1))).ToValueList()),
        };

        /// <summary>Makes what some fields take. The ports of a switch and a fork come from such fields.</summary>
        private ParameterValue Fitting(ParameterDefinition parameter) => parameter.Kind switch
        {
            ParameterKind.Texts => new ListValue(new[] { "a", "b", "c" }.Where(_ => Next(0, 1) == 0).Select(text => new TextValue(text)).ToValueList<ParameterValue>()),
            ParameterKind.Count => Next(0, 5),
            ParameterKind.Event => Next(101, 103),
            ParameterKind.Events => new ListValue([Next(101, 103), Next(101, 103)]),
            ParameterKind.Variables => new ListValue([Next(0, 9), Next(0, 9)]),
            _ => parameter.Default ?? Value(),
        };

        /// <summary>Makes a node, or another one in the place of one that is there.</summary>
        private Node Node(Node? before = null)
        {
            var type = before is not null ? Catalog.Find(before.Type)! : Next(0, 4) == 0 ? Catalog.Find(Pick("flow.switch", "flow.fork"))! : Pick([.. Catalog.Types]);

            return new Node
            {
                Id = before?.Id ?? Id<Node>(),
                Type = type.Key,
                TypeVersion = Pick(1, 1, 1, 7),
                Endpoint = Next(0, 3) == 0 ? Id<Endpoint>() : null,
                IsDisabled = Next(0, 9) == 0,
                Comment = Name(),
                Position = new(_random.NextDouble() * 1e3, -_random.NextDouble()),
                Parameters = type.Parameters.Where(_ => Next(0, 2) > 0)
                    .Select(parameter => new Field(parameter.Name, Next(0, 3) == 0 ? Value() : Fitting(parameter)))
                    .ToValueList(),
            };
        }

        private Endpoint Endpoint() => new()
        {
            Id = Id<Endpoint>(),
            Name = Name(),
            Role = Pick(EndpointRole.Host, EndpointRole.Equipment),
            Drive = Pick(EndpointDrive.Simulated, EndpointDrive.External),
            Placement = new(_random.NextDouble(), Next(-9, 9)),
            Definition = new()
            {
                Variables = [.. Enumerable.Range(0, Next(1, 3)).Select(_ => new VariableDefinition { Id = (uint)Next(0, 9), Name = Name(), Units = Name(), Format = (ItemFormat)Next(0, 12), Value = Value() })],
                Events = [new() { Id = (uint)Next(101, 103), Name = Name(), Variables = [(uint)Next(0, 9)] }],
                Alarms = [new() { Id = (ulong)Next(0, 2), Text = Name(), SetEvent = (uint)Next(100, 101) }],
            },
        };

        private Product Product(SimulationProject project) => new()
        {
            Id = Id<Product>(),
            Name = Name(),
            LotCode = Pick("L{number}", "{date:yyMMdd}", "{lot.id}", ""),
            LotSize = Next(-1, 30),
            UnitCode = Name(),
            Share = Next(0, 3),
            Route = [.. Enumerable.Range(0, Next(0, 3)).Select(_ => new Operation
            {
                Name = Name(),
                Machines = [.. project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment && Next(0, 1) == 0).Select(endpoint => endpoint.Id)],
                Preparation = Next(0, 2) == 0 ? Id<Scenario>() : null,
                Scenario = project.Scenarios.Count == 0 ? null : Pick([.. project.Scenarios]).Id,
                Recipe = Name(),
                Seconds = (decimal)_random.NextDouble(),
                FailRate = Pick(0m, 1.50m, -1m),
                Materials = Next(0, 1) == 0 ? [] : [new Material(Name(), Name(), Next(0, 9))],
            })],
        };

        private Link Link() => new()
        {
            Id = Id<Link>(),
            Host = new() { Endpoint = Id<Endpoint>(), DeviceId = (ushort)Next(0, 65535), Mode = Pick(ConnectionMode.Active, ConnectionMode.Passive) },
            Equipment = new() { Endpoint = Id<Endpoint>(), Mode = Pick(ConnectionMode.Active, ConnectionMode.Passive) },
            Transport = Next(0, 1) == 0 ? new InMemoryTransport() : new TcpTransport { Address = Name(), Port = Next(-5, 70000) },
            Timers = new() { T3 = new(_random.NextInt64()) },
            Delay = new(_random.NextInt64()),
        };
    }
}
