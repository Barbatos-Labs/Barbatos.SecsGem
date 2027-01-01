// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Dragging;

/// <summary>A step that something can become.</summary>
/// <param name="Type">What kind.</param>
/// <param name="Fields">What its fields hold.</param>
/// <param name="Machine">The machine that it is about, or null if nothing says so.</param>
internal sealed record StepOffer(NodeType Type, ValueList<Field> Fields, Id<Endpoint>? Machine = null);

/// <summary>A step that takes something into one of its fields.</summary>
/// <param name="Changed">The step as it is then.</param>
/// <param name="Text">What happens, for the label beside the pointer.</param>
/// <param name="IsInstead">Whether something else goes for it. What was only empty before, or a list that gets longer, asks nobody.</param>
internal sealed record FieldOffer(Node Changed, string Text, bool IsInstead = false);

/// <summary>Knows what can become of something that is dragged into a scenario.</summary>
/// <remarks>An event is one thing for the host, which waits for it, and another one for the machine, which has it happen. What fits best is first.</remarks>
public sealed class StepOffers(NodeCatalog nodes, IMessageCatalogue messages, IStudioTexts texts)
{
    private static readonly Dictionary<MachinePart, string[]> Kinds = new()
    {
        [MachinePart.Variable] = ["host.read-status", "host.define-reports", "host.start-trace"],
        [MachinePart.Constant] = ["host.read-constants"],
        [MachinePart.Event] = ["host.wait-for-event", "equipment.trigger-event", "host.on-event", "host.enable-events", "host.link-events"],
        [MachinePart.Report] = ["host.define-reports"],
        [MachinePart.Alarm] = ["equipment.set-alarm", "equipment.clear-alarm", "host.on-alarm", "host.enable-alarm"],
        [MachinePart.Command] = ["host.send-command", "equipment.on-command"],
    };

    // What a scenario does with a link: the first of them begins nearly every one.
    private static readonly string[] AtALink = ["link.connect", "link.disconnect", "link.linktest", "link.deselect", "fault.cut-cable"];

    /// <summary>Gives the steps that it can become, the likeliest first.</summary>
    internal IReadOnlyList<StepOffer> StepsFor(Dragged what, SimulationProject project, Scenario scenario)
    {
        switch (what)
        {
            case DraggedType { Type: var type }:
                return [new(type, [])];

            case DraggedScenario { Scenario: var other }:
                return other == scenario.Id ? [] : [Step("flow.scenario", null, new Field("scenario", other.Value))];

            case DraggedMachine { Machine: var machine }:
                return project.FindEndpoint(machine) is { Role: EndpointRole.Equipment } ? [Step("data.endpoint", machine)] : [];

            case DraggedLink { Link: var link }:
                return project.FindLink(link) is { Equipment.Endpoint: var end } ? [.. AtALink.Select(kind => Step(kind, end))] : [];

            case DraggedTemplate { Template: var template }:
                var kept = new Field("template", template.Value);
                return [Step("message.send", null, new Field("from", "host"), kept), Step("message.send", null, new Field("from", "equipment"), kept), Step("message.reply", null, kept)];

            case DraggedMessage message:
                return [.. OfMessage(message, project, scenario)];

            case DraggedPart part when project.FindEndpoint(part.Machine) is { } machine:
                return [.. Kinds[part.Part].Select(kind => Step(kind, part.Machine, [.. FieldsOf(kind, part, machine.Definition, scenario)])).Where(step => Makes(step.Type.Key, part, machine.Definition))];

            default:
                return [];
        }
    }

    /// <summary>Gives a step that does something with what a machine has, for somebody who does it at once and by hand.</summary>
    /// <param name="kind">What kind of step.</param>
    /// <param name="part">The event, the alarm or the command.</param>
    /// <param name="project">The project.</param>
    /// <param name="scenario">The scenario that runs, for its variables.</param>
    internal static Node? DeedOf(string kind, DraggedPart part, SimulationProject project, Scenario scenario)
        => project.FindEndpoint(part.Machine) is { } machine
            ? new Node { Id = new("by-hand"), Type = kind, Endpoint = part.Machine, Parameters = [.. FieldsOf(kind, part, machine.Definition, scenario)] }
            : null;

    /// <summary>Gives the fields of a step that take it.</summary>
    internal IReadOnlyList<FieldOffer> FieldsFor(Dragged what, Node node, SimulationProject project, Scenario scenario)
    {
        if (nodes.Find(node.Type) is not { } type)
        {
            return [];
        }

        var title = texts.TitleOf(node);
        var about = scenario.MachineOf(node);

        switch (what)
        {
            case DraggedMachine { Machine: var machine } when type.NeedsEndpoint && about != machine && project.FindEndpoint(machine) is { Role: EndpointRole.Equipment }:
                // Where a line says which machine it is, the field says nothing.
                return scenario.Edges.Any(edge => edge.To == new PortRef(node.Id, NodeType.MachinePort)) ? []
                    : [new(node with { Endpoint = machine }, texts.Fill("drop.machine", ("step", title), ("what", what.Title)), about is not null)];

            case DraggedScenario { Scenario: var other } when other != scenario.Id:
                return [.. Single(ParameterKind.Scenario, other.Value)];

            case DraggedTemplate { Template: var template }:
                return [.. Single(ParameterKind.MessageTemplate, template.Value)];

            case DraggedMessage message:
                return [.. Single(ParameterKind.StreamFunction, message.Key)];

            case DraggedPart part when type.NeedsEndpoint && (about is null || about == part.Machine) && project.FindEndpoint(part.Machine) is { } machine:
                return [.. OfPart(part, machine.Definition).Select(offer => offer with { Changed = offer.Changed with { Endpoint = offer.Changed.Endpoint ?? (about is null && !project.MachinesOf(scenario.Id).Contains(part.Machine) ? part.Machine : null) } })];

            default:
                return [];
        }

        IEnumerable<FieldOffer> Single(ParameterKind kind, ParameterValue value, params Field[] with) => type.Parameters
            .Where(parameter => parameter.Kind == kind && node[parameter.Name] != value)
            .Take(1)
            .Select(parameter => new FieldOffer(
                with.Aggregate(node.With(parameter.Name, value), (changed, field) => changed.With(field.Name, field.Value)),
                texts.Fill("drop.field", ("step", title), ("field", texts[TextExtensions.ParameterName(parameter.Name)]), ("what", what.Title)),
                node[parameter.Name] is not null));

        // Of a list each value is there once, whoever adds it.
        IEnumerable<FieldOffer> Added(ParameterKind kind, ParameterValue value, Func<ParameterValue, bool> isSame) => type.Parameters
            .Where(parameter => parameter.Kind == kind && !Items(node[parameter.Name]).Any(isSame))
            .Take(1)
            .Select(parameter => new FieldOffer(node.With(parameter.Name, new ListValue(Items(node[parameter.Name]).Add(value))), texts.Fill("drop.add", ("step", title), ("what", what.Title))));

        // Of groups of numbers each can have another one: a report its variables, an event its reports.
        IEnumerable<FieldOffer> Within(ParameterKind kind, string named, string list, ParameterValue value)
            => type.Parameters.Where(parameter => parameter.Kind == kind).Take(1).SelectMany(parameter =>
            {
                var groups = Items(node[parameter.Name]);

                return groups.OfType<GroupValue>().Where(group => !Items(group[list]).Contains(value)).Select(group =>
                {
                    var longer = Group([.. group.Fields.Where(field => field.Name != list), new Field(list, new ListValue(Items(group[list]).Add(value)))]);
                    return new FieldOffer(
                        node.With(parameter.Name, new ListValue(groups.Map(other => ReferenceEquals(other, group) ? longer : other))),
                        texts.Fill($"drop.{list}", ("step", title), ("what", what.Title), ("to", $"{group[named]}")));
                });
            });

        IEnumerable<FieldOffer> OfPart(DraggedPart part, EquipmentDefinition machine) => part.Part switch
        {
            MachinePart.Event =>
            [
                .. Single(ParameterKind.Event, part.Id, [.. ValuesOf(type.Key, part, machine, scenario)]),
                .. Added(ParameterKind.Events, part.Id, item => item == part.Id),
                .. Added(ParameterKind.EventReports, Group(new("event", part.Id), new("reports", ReportsFor(part, machine, scenario))), item => item is GroupValue group && group["event"] == part.Id),
            ],
            MachinePart.Alarm => Single(ParameterKind.Alarm, part.Id),
            MachinePart.Command => Single(ParameterKind.Command, part.Id, [.. ValuesOf(type.Key, part, machine, scenario)]),
            MachinePart.Constant => Added(ParameterKind.Constants, part.Id, item => item == part.Id),
            MachinePart.Report =>
            [
                .. Added(ParameterKind.Reports, Report(part, machine), item => item is GroupValue group && group["id"] == part.Id),
                .. Within(ParameterKind.EventReports, "event", "reports", part.Id),
            ],
            MachinePart.Variable =>
            [
                .. IsData(part, machine) ? [] : Added(ParameterKind.Variables, part.Id, item => item == part.Id),
                .. Within(ParameterKind.Reports, "id", "variables", part.Id),
                .. type.Key == "equipment.trigger-event" && machine.Variables.Find(variable => variable.Id == Number(part.Id)) is { } variable
                    ? Added(ParameterKind.NamedValues, Named(variable.Name, variable.Format, variable.Value, scenario), item => item is GroupValue group && $"{group["name"]}" == variable.Name)
                    : [],
            ],
            _ => [],
        };
    }

    private static uint Number(ParameterValue id) => id is NumberValue { Number: >= 0 and <= uint.MaxValue } number ? (uint)number.Number : 0;

    private static ValueList<ParameterValue> Items(ParameterValue? value) => value is ListValue list ? list.Items : [];

    private static GroupValue Group(params ValueList<Field> fields) => new(fields);

    private static bool Has(EquipmentDefinition machine, MachinePart part, ParameterValue id) => part switch
    {
        MachinePart.Event => machine.Events.Any(item => item.Id == Number(id)),
        MachinePart.Alarm => machine.Alarms.Any(item => item.Id == Number(id)),
        _ => machine.Commands.Any(item => item.Name == $"{id}"),
    };

    private static bool IsData(DraggedPart part, EquipmentDefinition machine)
        => machine.Variables.Find(variable => variable.Id == Number(part.Id)) is { Kind: VariableKind.Data };

    /// <summary>A data variable has a value only while its event is reported, so there is nothing to read.</summary>
    private static bool Makes(string kind, DraggedPart part, EquipmentDefinition machine)
        => part.Part != MachinePart.Variable || kind == "host.define-reports" || !IsData(part, machine);

    private static GroupValue Report(DraggedPart part, EquipmentDefinition machine) => Group(
        new("id", part.Id),
        new("variables", new ListValue([.. machine.Reports.Find(report => report.Id == Number(part.Id))?.Variables.Select(id => (ParameterValue)id) ?? []])));

    /// <summary>Gives the fields that a new step has, with all that is known already.</summary>
    private static IEnumerable<Field> FieldsOf(string kind, DraggedPart part, EquipmentDefinition machine, Scenario scenario)
    {
        var one = new ListValue([part.Id]);

        return kind switch
        {
            "host.read-status" => [new("variables", one)],
            "host.start-trace" => [new("trace", 1), new("seconds", 1), new("samples", 10), new("variables", one)],
            "host.define-reports" when part.Part == MachinePart.Variable =>
                [new("reports", new ListValue([Group(new("id", machine.Reports.Select(report => report.Id).Append(0u).Max() + 1), new("variables", one))]))],
            "host.define-reports" => [new("reports", new ListValue([Report(part, machine)]))],
            "host.read-constants" => [new("constants", one)],
            "host.enable-events" => [new("events", one)],
            "host.link-events" => [new("events", new ListValue([Group(new("event", part.Id), new("reports", ReportsFor(part, machine, scenario)))]))],
            _ => [new(part.Part switch { MachinePart.Alarm => "alarm", MachinePart.Command => "command", _ => "event" }, part.Id), .. ValuesOf(kind, part, machine, scenario)],
        };
    }

    /// <summary>Gives the reports that belong to an event: those that the scenario defines with a variable of it.</summary>
    /// <remarks>An event without a report says that something has happened, and not to which lot. Nobody links it to say only that.</remarks>
    private static ListValue ReportsFor(DraggedPart part, EquipmentDefinition machine, Scenario scenario)
    {
        var variables = machine.Events.Find(item => item.Id == Number(part.Id))?.Variables ?? [];

        return new ListValue(
        [
            .. scenario.Nodes
                .Where(node => node.Type == "host.define-reports" && scenario.MachineOf(node) == part.Machine)
                .SelectMany(node => Items(node["reports"]))
                .OfType<GroupValue>()
                .Where(report => Items(report["variables"]).Any(variable => variables.Contains(Number(variable))))
                .Select(report => report["id"])
                .OfType<ParameterValue>()
                .Distinct(),
        ]);
    }

    /// <summary>Gives the values that go along with an event that happens, or with a command that is sent. Somebody has only to write what they are.</summary>
    private static IEnumerable<Field> ValuesOf(string kind, DraggedPart part, EquipmentDefinition machine, Scenario scenario)
    {
        var (field, values) = kind switch
        {
            "equipment.trigger-event" => ("values", machine.Events.Find(item => item.Id == Number(part.Id))?.Variables
                .Select(id => machine.Variables.Find(variable => variable.Id == id))
                .OfType<VariableDefinition>()
                .Where(variable => variable.Kind == VariableKind.Data)
                .Select(variable => Named(variable.Name, variable.Format, variable.Value, scenario))),
            "host.send-command" => ("parameters", machine.Commands.Find(command => command.Name == $"{part.Id}")?.Parameters
                .Select(parameter => Named(parameter.Name, parameter.Format, null, scenario))),
            _ => (string.Empty, null),
        };

        return values?.ToList() is { Count: > 0 } all ? [new Field(field, new ListValue([.. all]))] : [];
    }

    /// <summary>Gives a value by its name: that of the scenario if it has one that is called so, or one to begin with.</summary>
    private static ParameterValue Named(string name, ItemFormat format, ParameterValue? value, Scenario scenario)
    {
        var plain = Plain(name);
        var own = scenario.Variables.Find(variable => Plain(variable.Name) is { Length: > 0 } other && (other == plain || $"{other}id" == plain));

        return Group(new("name", name), new("value", own is not null ? new VariableValue(own.Name) : value ?? format switch
        {
            ItemFormat.Ascii => string.Empty,
            ItemFormat.Boolean => false,
            _ => (ParameterValue)0,
        }));

        static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();
    }

    private StepOffer Step(string kind, Id<Endpoint>? machine, params ValueList<Field> fields) => new(nodes.Find(kind)!, fields, machine);

    /// <summary>What has a step of its own is that step first. Any message can be sent as it is, and waited for.</summary>
    private IEnumerable<StepOffer> OfMessage(DraggedMessage message, SimulationProject project, Scenario scenario)
    {
        var from = message.Sender == MessageSender.Equipment ? "equipment" : "host";
        var sml = new Field("sml", message.Sml ?? messages.Messages.FirstOrDefault(IsIt) switch { { } info => messages.Sample(info), _ => message.Key });

        if (!message.IsPrimary)
        {
            return [Step("message.reply", null, sml), Step("check.expect-message", message.Machine, new("from", from), new("message", message.Key))];
        }

        return
        [
            .. nodes.Types.Where(type => type.Messages == message.Key && type.Category is "host" or "equipment").Select(type => new StepOffer(type, [.. About(type)], message.Machine)),
            Step("message.send", message.Machine, new("from", from), sml),
            Step("check.expect-message", message.Machine, new("from", from), new("message", message.Key)),
            Step("message.on", message.Machine, new("from", from), new("message", message.Key)),
        ];

        // What went over a link was about an event, an alarm or a command. As a customer has it the number may be none of the machine's.
        IEnumerable<Field> About(NodeType type)
        {
            MachinePart? kind = message.Key switch { "S6F11" => MachinePart.Event, "S5F1" => MachinePart.Alarm, "S2F41" => MachinePart.Command, _ => null };

            return kind is { } part && message is { Subject: { } subject, Machine: { } id } && project.FindEndpoint(id)?.Definition is { } machine && Has(machine, part, subject)
                ? FieldsOf(type.Key, new DraggedPart(message.Title, id, part, subject), machine, scenario) : [];
        }

        bool IsIt(MessageInfo info) => info.Stream == message.Stream && info.Function == message.Function && (info.Sender == message.Sender || info.Sender == MessageSender.Either);
    }
}
