// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Net;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Domain.Validation;

/// <summary>Finds what would keep a project from running as somebody means it.</summary>
/// <remarks>
/// It looks at a project as it is, in the middle of the work or as a merge left it, and says all there is to
/// say at once. Nothing it finds keeps a project from being opened, changed or saved.
/// </remarks>
/// <param name="catalog">The kinds of node there are.</param>
/// <param name="checks">Those of other layers, for what the domain cannot see.</param>
public sealed class ProjectValidator(NodeCatalog catalog, IEnumerable<IProjectCheck>? checks = null)
{
    private readonly IProjectCheck[] _checks = [.. checks ?? []];

    /// <summary>Looks at a project.</summary>
    public ValueList<Issue> Validate(SimulationProject project)
    {
        var found = new List<Issue>();
        CheckEndpoints(project, found);
        CheckLinks(project, found);
        CheckRecursion(project, found);
        CheckCustomers(project, found);
        new ProductionCheck(project, found).Run();

        foreach (var scenario in project.Scenarios)
        {
            new ScenarioCheck(project, scenario, catalog, found).Run();
        }

        found.AddRange(_checks.SelectMany(check => check.Check(project)));
        return found.ToValueList();
    }

    private static void CheckEndpoints(SimulationProject project, List<Issue> found)
    {
        foreach (var endpoint in project.Endpoints)
        {
            var where = new IssueLocation { Endpoint = endpoint.Id };

            if (endpoint.Role == EndpointRole.Equipment)
            {
                var links = project.Links.Count(link => link.Equipment.Endpoint == endpoint.Id);

                if (links > 1)
                {
                    found.Add(IssueKinds.ManyLinks.At(where, ("endpoint", endpoint.Name), ("count", Text(links))));
                }
            }

            CheckDefinition(endpoint.Definition, where, found);
        }
    }

    private static void CheckDefinition(EquipmentDefinition definition, IssueLocation where, List<Issue> found)
    {
        Twice(definition.Variables.Select(variable => Text(variable.Id)), "variable");
        Twice(definition.Constants.Select(constant => Text(constant.Id)), "constant");
        Twice(definition.Events.Select(@event => Text(@event.Id)), "event");
        Twice(definition.Reports.Select(report => Text(report.Id)), "report");
        Twice(definition.Alarms.Select(alarm => Text(alarm.Id)), "alarm");
        Twice(definition.Commands.Select(command => command.Name), "command");

        var variables = definition.Variables.Select(variable => variable.Id).ToHashSet();
        var events = definition.Events.Select(@event => @event.Id).ToHashSet();

        foreach (var variable in definition.Variables)
        {
            Fits("Variable", variable.Id, variable.Format, variable.Value);
        }

        foreach (var constant in definition.Constants)
        {
            Fits("Constant", constant.Id, constant.Format, constant.Value);
        }

        foreach (var @event in definition.Events)
        {
            Names($"Event {@event.Id}", "variable", @event.Variables, variables);
        }

        foreach (var report in definition.Reports)
        {
            Names($"Report {report.Id}", "variable", report.Variables, variables);
        }

        foreach (var alarm in definition.Alarms)
        {
            if (alarm.Id == 0)
            {
                found.Add(IssueKinds.AlarmZero.At(where with { Member = "alarm:0" }));
            }

            Names($"Alarm {alarm.Id}", "event", new[] { alarm.SetEvent, alarm.ClearEvent }.OfType<uint>(), events);
        }

        void Twice(IEnumerable<string> names, string what)
        {
            foreach (var same in names.GroupBy(name => name, StringComparer.Ordinal).Where(same => same.Skip(1).Any()))
            {
                found.Add(IssueKinds.DefinedTwice.At(where with { Member = $"{what}:{same.Key}" }, ("what", what), ("id", same.Key)));
            }
        }

        void Names(string place, string what, IEnumerable<uint> named, HashSet<uint> known)
        {
            foreach (var id in named.Where(id => !known.Contains(id)).Distinct())
            {
                found.Add(IssueKinds.PartNotDefined.At(where with { Member = $"{what}:{id}" }, ("where", place), ("what", what), ("id", Text(id))));
            }
        }

        void Fits(string what, uint id, ItemFormat format, ParameterValue? value)
        {
            if (value is not null && !format.Holds(value))
            {
                found.Add(IssueKinds.DoesNotFit.At(
                    where with { Member = $"{what.ToLowerInvariant()}:{id}" },
                    ("what", what),
                    ("id", Text(id)),
                    ("format", format.ToString()),
                    ("value", Shown(value))));
            }
        }
    }

    private static void CheckLinks(SimulationProject project, List<Issue> found)
    {
        foreach (var link in project.Links)
        {
            var where = new IssueLocation { Link = link.Id };
            var host = End(link.Host, EndpointRole.Host);
            var equipment = End(link.Equipment, EndpointRole.Equipment);

            if (link.Host.DeviceId != link.Equipment.DeviceId)
            {
                found.Add(IssueKinds.DeviceIdsDiffer.At(where, ("host", Text(link.Host.DeviceId)), ("equipment", Text(link.Equipment.DeviceId))));
            }

            foreach (var id in new[] { link.Host.DeviceId, link.Equipment.DeviceId }.Where(id => id > 0x7FFF).Distinct())
            {
                found.Add(IssueKinds.BadDeviceId.At(where, ("value", Text(id))));
            }

            if (link.Host.Mode == link.Equipment.Mode)
            {
                found.Add(IssueKinds.SameMode.At(where, ("mode", link.Host.Mode.ToString())));
            }

            if (host is { Drive: EndpointDrive.External } && equipment is { Drive: EndpointDrive.External })
            {
                found.Add(IssueKinds.BothExternal.At(where));
            }
            else if (link.Transport is InMemoryTransport && new[] { host, equipment }.FirstOrDefault(end => end is { Drive: EndpointDrive.External }) is { } outside)
            {
                found.Add(IssueKinds.ExternalInMemory.At(where, ("endpoint", outside.Name)));
            }

            if (link.Transport is TcpTransport tcp && (!IPAddress.TryParse(tcp.Address, out _) || tcp.Port is < 1 or > 65535))
            {
                found.Add(IssueKinds.BadAddress.At(where, ("address", tcp.Address), ("port", Text(tcp.Port))));
            }

            if (link.Delay < TimeSpan.Zero || (link.Delay > TimeSpan.Zero && link.Transport is not InMemoryTransport))
            {
                found.Add(IssueKinds.BadDelay.At(where, ("value", Text(link.Delay.TotalSeconds))));
            }

            CheckTimers(link.Timers, where, found);

            Endpoint? End(LinkEnd end, EndpointRole role)
            {
                var at = project.FindEndpoint(end.Endpoint);

                if (at?.Role == role)
                {
                    return at;
                }

                found.Add(IssueKinds.BadEnd.At(where, ("role", role == EndpointRole.Host ? "host" : "machine"), ("endpoint", end.Endpoint.Value)));
                return null;
            }
        }
    }

    /// <summary>The rules that the library under Studio has for its options, so that they are seen before a run.</summary>
    private static void CheckTimers(LinkTimers timers, IssueLocation where, List<Issue> found)
    {
        Check("T3", timers.T3, timers.T3 > TimeSpan.Zero, "more than 0");
        Check("T5", timers.T5, timers.T5 > TimeSpan.Zero, "more than 0");
        Check("T6", timers.T6, timers.T6 > TimeSpan.Zero && timers.T6 < timers.T3, "more than 0 and less than T3");
        Check("T7", timers.T7, timers.T7 > TimeSpan.Zero, "more than 0");
        Check("T8", timers.T8, timers.T8 > TimeSpan.Zero && timers.T8 < timers.T3, "more than 0 and less than T3");
        Check("Linktest", timers.LinkTest, timers.LinkTest == TimeSpan.Zero || timers.LinkTest > timers.T6, "0 for none, or more than T6");

        void Check(string timer, TimeSpan value, bool holds, string rule)
        {
            if (!holds)
            {
                found.Add(IssueKinds.BadTimer.At(where with { Member = timer }, ("timer", timer), ("value", Text(value.TotalSeconds)), ("rule", rule)));
            }
        }
    }

    /// <summary>A scenario that runs itself, through others or not, never ends.</summary>
    private static void CheckRecursion(SimulationProject project, List<Issue> found)
    {
        var runs = project.Scenarios.ToDictionary(
            scenario => scenario.Id.Value,
            scenario => scenario.Nodes.Where(node => !node.IsDisabled && node.Type == "flow.scenario").Select(node => (node["scenario"] as TextValue)?.Text ?? string.Empty).ToArray());

        foreach (var scenario in project.Scenarios)
        {
            if (WayBack(scenario.Id.Value) is { } way)
            {
                found.Add(IssueKinds.RunsItself.At(new IssueLocation { Scenario = scenario.Id }, ("way", string.Join(" > ", way))));
            }
        }

        // The shortest way from a scenario to itself, by looking at all that are one step further each time.
        List<string>? WayBack(string start)
        {
            var seen = new HashSet<string>();
            var next = new Queue<List<string>>([[start]]);

            while (next.TryDequeue(out var way))
            {
                foreach (var target in runs.GetValueOrDefault(way[^1], []))
                {
                    if (target == start)
                    {
                        return [.. way, target];
                    }

                    if (seen.Add(target))
                    {
                        next.Enqueue([.. way, target]);
                    }
                }
            }

            return null;
        }
    }

    /// <summary>Looks for differences about nothing. Whether what a customer has is right is seen when it is looked at as theirs.</summary>
    private void CheckCustomers(SimulationProject project, List<Issue> found)
    {
        foreach (var customer in project.Customers)
        {
            var lost = new List<(string What, string Id, IssueLocation Where)>();

            foreach (var change in customer.Endpoints)
            {
                var where = new IssueLocation { Customer = customer.Id, Endpoint = change.Endpoint };

                if (project.FindEndpoint(change.Endpoint) is not { Definition: var definition })
                {
                    lost.Add(("endpoint", change.Endpoint.Value, where));
                    continue;
                }

                Numbers("variable", change.Numbers.Variables, definition.Variables.Select(variable => variable.Id));
                Numbers("constant", change.Numbers.Constants, definition.Constants.Select(constant => constant.Id));
                Numbers("event", change.Numbers.Events, definition.Events.Select(@event => @event.Id));
                Numbers("report", change.Numbers.Reports, definition.Reports.Select(report => report.Id));
                Numbers("alarm", change.Numbers.Alarms, definition.Alarms.Select(alarm => alarm.Id));
                Numbers("command", change.Numbers.Commands, definition.Commands.Select(command => command.Name));

                void Numbers<T>(string what, ValueList<Renamed<T>> changes, IEnumerable<T> known)
                    where T : IComparable<T>, IEquatable<T>
                    => lost.AddRange(changes.Select(number => number.From).Except(known).Select(id => (what, $"{id}", where with { Member = $"{what}:{id}" })));
            }

            foreach (var change in customer.Links.Where(change => project.FindLink(change.Link) is null))
            {
                lost.Add(("link", change.Link.Value, new IssueLocation { Customer = customer.Id, Link = change.Link }));
            }

            foreach (var change in customer.Nodes)
            {
                var where = new IssueLocation { Customer = customer.Id, Scenario = change.Scenario, Node = change.Node };

                if (project.FindScenario(change.Scenario)?.FindNode(change.Node) is not { } node)
                {
                    lost.Add(("node", $"{change.Scenario}/{change.Node}", where));
                }
                else if (catalog.Find(node.Type) is { } type)
                {
                    lost.AddRange(change.Fields.Where(field => type.Parameters.Find(parameter => parameter.Name == field.Name) is null)
                        .Select(field => ("field", $"{change.Scenario}/{change.Node}: {field.Name}", where with { Member = field.Name })));
                }
            }

            found.AddRange(lost.Select(one => IssueKinds.LostOverride.At(one.Where, ("customer", customer.Name), ("what", one.What), ("id", one.Id))));
        }
    }

    private static string Text(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);

    private static string Shown(ParameterValue value) => value is TextValue ? $"'{value}'" : value.ToString();

    /// <summary>What there is to say about one scenario.</summary>
    private sealed class ScenarioCheck(SimulationProject project, Scenario scenario, NodeCatalog catalog, List<Issue> found)
    {
        private readonly Dictionary<Id<Node>, Node> _nodes = scenario.Nodes.ToDictionary(node => node.Id);
        private readonly ILookup<Id<Node>, Edge> _into = scenario.Edges.ToLookup(edge => edge.To.Node);
        private readonly ILookup<Id<Node>, Edge> _outOf = scenario.Edges.ToLookup(edge => edge.From.Node);
        private readonly bool _isForLots = project.IsForLots(scenario.Id);

        // Those that go through it because of a route. A node that names no machine is about each of them.
        private readonly Endpoint[] _machines = [.. project.MachinesOf(scenario.Id).Select(project.FindEndpoint).OfType<Endpoint>().Where(machine => machine.Role == EndpointRole.Equipment)];

        public void Run()
        {
            CheckEdges();

            foreach (var node in scenario.Nodes)
            {
                var where = new IssueLocation { Scenario = scenario.Id, Node = node.Id };

                if (catalog.Find(node.Type) is not { } type || node.TypeVersion > type.Version || node.TypeVersion < 1)
                {
                    found.Add(IssueKinds.UnknownType.At(where, ("type", node.Type), ("version", Text(node.TypeVersion))));
                    continue;
                }

                // It is skipped when it runs, so what is wrong with it does not matter.
                if (!node.IsDisabled)
                {
                    var machines = CheckMachine(node, type, where);
                    CheckPorts(node, type, where);
                    CheckFields(node, type, where, machines);

                    foreach (var machine in machines)
                    {
                        CheckActor(node, type, where, machine);
                    }

                    if (type.NeedsLot && !_isForLots)
                    {
                        found.Add(IssueKinds.NoLot.At(where, ("name", type.Key)));
                    }
                }
            }
        }

        private void CheckEdges()
        {
            // Each edge is judged as if it were drawn last, with all the others there.
            foreach (var edge in scenario.Edges)
            {
                if (IsUnknown(edge.From.Node) || IsUnknown(edge.To.Node))
                {
                    continue;
                }

                var others = scenario with { Edges = scenario.Edges.RemoveAll(other => ReferenceEquals(other, edge)) };

                if (others.WhyNotJoin(edge, catalog) is { } reason)
                {
                    found.Add(IssueKinds.BadEdge.At(reason.Where, ("edge", edge.ToString()), ("reason", reason.Message)));
                }
            }

            bool IsUnknown(Id<Node> id) => _nodes.TryGetValue(id, out var node) && catalog.Find(node.Type) is null;
        }

        private void CheckPorts(Node node, NodeType type, IssueLocation where)
        {
            foreach (var port in type.PortsOf(node))
            {
                if (port is { Kind: PortKind.Flow, Direction: PortDirection.Input } && !_into[node.Id].Any(edge => edge.To.Port == port.Name))
                {
                    found.Add(IssueKinds.Unreachable.At(where with { Member = port.Name }));
                }

                if (port is { IsRequired: true, Direction: PortDirection.Input } && !_into[node.Id].Any(edge => edge.To.Port == port.Name))
                {
                    found.Add(IssueKinds.MissingInput.At(where with { Member = port.Name }, ("port", port.Name)));
                }

                if (port is { Name: "timeout", Kind: PortKind.Flow, Direction: PortDirection.Output } && type.IsWait && !_outOf[node.Id].Any(edge => edge.From.Port == port.Name))
                {
                    found.Add(IssueKinds.NoTimeout.At(where with { Member = port.Name }));
                }
            }
        }

        /// <summary>Finds the machines a node is about: the one at its port first, then the one on the node itself, and then those of the route.</summary>
        private Endpoint[] CheckMachine(Node node, NodeType type, IssueLocation where)
        {
            if (!type.NeedsEndpoint)
            {
                return [];
            }

            var id = node.Endpoint;

            if (_into[node.Id].FirstOrDefault(edge => edge.To.Port == NodeType.MachinePort) is { } edge)
            {
                id = _nodes.GetValueOrDefault(edge.From.Node)?.Endpoint;
            }

            if (id is null && _machines.Length > 0)
            {
                return _machines;
            }

            if (id is null || project.FindEndpoint(id.Value) is not { Role: EndpointRole.Equipment } machine)
            {
                found.Add(IssueKinds.NoEndpoint.At(where));
                return [];
            }

            // One that the route does not bring is somebody else whom the scenario needs. One of those that it does is a mistake with every other lot.
            if (_machines.Length > 1 && _machines.Contains(machine))
            {
                found.Add(IssueKinds.ForOneAlone.At(where, ("machine", machine.Name), ("count", Text(_machines.Length))));
            }

            return [machine];
        }

        /// <summary>Looks whether whoever has to do it is in Studio, where somebody can be told to.</summary>
        private void CheckActor(Node node, NodeType type, IssueLocation where, Endpoint machine)
        {
            var host = project.Links.Find(link => link.Equipment.Endpoint == machine.Id) is { } link ? project.FindEndpoint(link.Host.Endpoint) : null;
            var (actor, other) = type.ActorOf(node) switch
            {
                EndpointRole.Equipment => (machine, host),
                EndpointRole.Host => (host, machine),
                _ => (null, null),
            };

            // If neither is, the link is what is wrong, and it says so once.
            if (actor is { Drive: EndpointDrive.External } && other is not { Drive: EndpointDrive.External })
            {
                found.Add(IssueKinds.NotOurs.At(where, ("endpoint", actor.Name)));
            }
        }

        private void CheckFields(Node node, NodeType type, IssueLocation where, Endpoint[] machines)
        {
            foreach (var parameter in type.Parameters)
            {
                var here = where with { Member = parameter.Name };

                if (node[parameter.Name] is not { } value)
                {
                    if (parameter.IsRequired)
                    {
                        found.Add(IssueKinds.MissingParameter.At(here, ("parameter", parameter.Name)));
                    }
                }
                else if (!parameter.Takes(value))
                {
                    found.Add(IssueKinds.BadParameter.At(here, ("parameter", parameter.Name), ("value", Shown(value)), ("expected", parameter.Expected())));
                }
                else
                {
                    CheckNames(parameter, value, here, machines);
                }
            }

            foreach (var field in node.Parameters.Where(field => type.Parameters.Find(parameter => parameter.Name == field.Name) is null))
            {
                found.Add(IssueKinds.BadParameter.At(where with { Member = field.Name }, ("parameter", field.Name), ("value", Shown(field.Value)), ("expected", "nothing, because there is no such field")));
            }

            if (type.NeedsOneOf.Count > 0 && type.NeedsOneOf.All(name => node[name] is null))
            {
                found.Add(IssueKinds.MissingParameter.At(where with { Member = type.NeedsOneOf[0] }, ("parameter", string.Join("' or '", type.NeedsOneOf))));
            }
        }

        private void CheckNames(ParameterDefinition parameter, ParameterValue value, IssueLocation where, Endpoint[] machines)
        {
            var described = machines.Where(IsDescribed).ToArray();

            switch (parameter.Kind)
            {
                case ParameterKind.Event:
                    Defined("event", [((NumberValue)value).Number], definition => definition.Events.Select(@event => (decimal)@event.Id));
                    break;
                case ParameterKind.Events:
                    Defined("event", ParameterRules.Numbers(value).Select(id => (decimal)id), definition => definition.Events.Select(@event => (decimal)@event.Id));
                    break;
                case ParameterKind.EventReports:
                    Defined("event", ParameterRules.Groups(value).Select(group => ((NumberValue)group["event"]!).Number), definition => definition.Events.Select(@event => (decimal)@event.Id));
                    break;
                case ParameterKind.Alarm:
                    Defined("alarm", [((NumberValue)value).Number], definition => definition.Alarms.Select(alarm => (decimal)alarm.Id));
                    break;
                case ParameterKind.Variables:
                    Defined("variable", ParameterRules.Numbers(value).Select(id => (decimal)id), Variables);
                    break;
                case ParameterKind.Reports:
                    Defined("variable", ParameterRules.Groups(value).SelectMany(group => ParameterRules.Numbers(group["variables"])).Select(id => (decimal)id), Variables);
                    break;
                case ParameterKind.Constants:
                    Defined("constant", ParameterRules.Numbers(value).Select(id => (decimal)id), definition => definition.Constants.Select(constant => (decimal)constant.Id));
                    break;
                case ParameterKind.Command:
                    var name = ((TextValue)value).Text;

                    foreach (var machine in described.Where(machine => machine.Definition.Commands.Find(command => command.Name == name) is null))
                    {
                        found.Add(IssueKinds.NotDefined.At(where, ("endpoint", machine.Name), ("what", "command"), ("id", name)));
                    }

                    break;
                case ParameterKind.Scenario when !project.Scenarios.Any(other => other.Id.Value == ((TextValue)value).Text):
                    found.Add(IssueKinds.NotInProject.At(where, ("what", "scenario"), ("id", ((TextValue)value).Text)));
                    break;
                case ParameterKind.MessageTemplate when !project.Messages.Any(message => message.Id.Value == ((TextValue)value).Text):
                    found.Add(IssueKinds.NotInProject.At(where, ("what", "message template"), ("id", ((TextValue)value).Text)));
                    break;
                case ParameterKind.ScenarioVariable:
                    Known(((TextValue)value).Text);
                    break;
                default:
                    break;
            }

            foreach (var name in VariablesIn(value).Concat(Blanks.In(value)).Distinct())
            {
                Known(name);
            }

            static IEnumerable<decimal> Variables(EquipmentDefinition definition) => definition.Variables.Select(variable => (decimal)variable.Id);

            void Defined(string what, IEnumerable<decimal> ids, Func<EquipmentDefinition, IEnumerable<decimal>> known)
            {
                foreach (var machine in described)
                {
                    foreach (var id in ids.Except(known(machine.Definition)))
                    {
                        found.Add(IssueKinds.NotDefined.At(where, ("endpoint", machine.Name), ("what", what), ("id", Text(id))));
                    }
                }
            }

            void Known(string name)
            {
                // What the scenario itself has under a name goes before what a lot has.
                if (scenario.Variables.Find(variable => variable.Name == name) is not null)
                {
                    return;
                }

                if (!Blanks.IsMeant(name))
                {
                    found.Add(IssueKinds.NoSuchVariable.At(where, ("name", name)));
                }
                else if (!Blanks.IsKnown(name))
                {
                    found.Add(IssueKinds.NoSuchBlank.At(where, ("name", name)));
                }
                else if (Blanks.NeedsLot(name) ? !_isForLots : Blanks.NeedsStep(name) && _machines.Length == 0)
                {
                    found.Add(IssueKinds.NoLot.At(where, ("name", $"{{{name}}}")));
                }
            }
        }

        /// <summary>A real machine that nobody described has everything, as far as Studio knows.</summary>
        private static bool IsDescribed(Endpoint machine)
            => !(machine.Drive == EndpointDrive.External && machine.Definition == EquipmentDefinition.Empty);

        private static IEnumerable<string> VariablesIn(ParameterValue value) => value switch
        {
            VariableValue variable => [variable.Name],
            ListValue list => list.Items.SelectMany(VariablesIn),
            GroupValue group => group.Fields.SelectMany(field => VariablesIn(field.Value)),
            _ => [],
        };
    }
}
