// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using static Barbatos.SecsGemStudio.Domain.Graph.PortDirection;
using static Barbatos.SecsGemStudio.Domain.Graph.PortKind;

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>The kinds of node that Studio comes with.</summary>
/// <remarks>
/// A key and the names of its ports and fields are in the files of whoever has used it, so they stay.
/// </remarks>
public static class StandardNodes
{
    /// <summary>The most branches that a fork has.</summary>
    public const int MostBranches = 16;

    private static readonly PortDefinition In = new("in", Flow, Input);
    private static readonly PortDefinition Next = new("next", Flow, Output);
    private static readonly PortDefinition Timeout = new("timeout", Flow, Output) { IsTrouble = true };
    private static readonly PortDefinition Refused = new("refused", Flow, Output) { IsTrouble = true };
    private static readonly PortDefinition Failed = new("failed", Flow, Output) { IsTrouble = true };
    private static readonly PortDefinition Reply = new("reply", Message, Output);
    private static readonly PortDefinition Arrived = new("message", Message, Output);
    private static readonly PortDefinition Machine = new(NodeType.MachinePort, PortKind.Endpoint, Input);
    private static readonly ParameterDefinition Enabled = new("enabled", ParameterKind.Flag) { Default = true };
    private static readonly ParameterDefinition From = new("from", ParameterKind.Choice) { Choices = ["host", "equipment"], Default = "host" };
    private static readonly ParameterDefinition Culprit = From with { Default = "equipment" };

    /// <summary>Gets them.</summary>
    public static NodeCatalog Catalog { get; } = new([.. Steering(), .. Checking(), .. Data(), .. Links(), .. Hosts(), .. Machines(), .. Messages(), .. Faults(), .. Lots()]);

    private static IEnumerable<NodeType> Steering() =>
    [
        new()
        {
            Key = "flow.start",
            Summary = "Where the scenario begins.",
            Ports = [Next],
        },
        new()
        {
            Key = "flow.delay",
            Summary = "Waits, on the simulated clock.",
            Ports = [In, Next],
            Parameters = [new("seconds", ParameterKind.Seconds, IsRequired: true)],
        },
        new()
        {
            Key = "flow.branch",
            Summary = "Goes one way if the condition is true and the other if it is not.",
            Ports = [In, new("condition", Value, Input, IsRequired: true), new("true", Flow, Output), new("false", Flow, Output)],
        },
        new()
        {
            Key = "flow.chance",
            Summary = "Goes one way as many times out of a hundred as it says, and the other way else.",
            Ports = [In, new("yes", Flow, Output), new("no", Flow, Output)],
            Parameters = [new("percent", ParameterKind.Number, IsRequired: true)],
            Past = "no",
        },
        new()
        {
            Key = "flow.switch",
            Summary = "Goes the way of the case that has the value in it. A case is one value or several with commas between them.",
            Ports = [In, new("value", Value, Input, IsRequired: true), new("otherwise", Flow, Output)],
            Parameters = [new("cases", ParameterKind.Texts, IsRequired: true)],
            PortsFromFields = node => node["cases"] is ListValue cases
                ? cases.Items.OfType<TextValue>().Select(text => new PortDefinition($"case:{text.Text}", Flow, Output))
                : [],
        },
        new()
        {
            Key = "flow.loop",
            Summary = "Goes through the body a number of times, and then on. The index is 1 the first time.",
            Ports = [In, new("body", Flow, Output), new("done", Flow, Output), new("index", Value, Output)],
            Parameters = [new("count", ParameterKind.Count, IsRequired: true)],
            Past = "done",
        },
        new()
        {
            Key = "flow.fork",
            Summary = "Goes several ways at the same time.",
            Ports = [In],
            Parameters = [new("branches", ParameterKind.Count) { Least = 2, Most = MostBranches, Default = 2 }],
            PortsFromFields = node => Enumerable.Range(1, BranchesOf(node)).Select(branch => new PortDefinition($"branch-{branch}", Flow, Output)),
        },
        new()
        {
            Key = "flow.join",
            Summary = "Goes on when everything that leads here has arrived.",
            Ports = [In, Next],
        },
        new()
        {
            Key = "flow.scenario",
            Summary = "Runs another scenario of the project and goes on when it is over. A variable that both have is one variable.",
            Ports = [In, Next],
            Parameters = [new("scenario", ParameterKind.Scenario, IsRequired: true)],
        },
        new()
        {
            Key = "flow.set-variable",
            Summary = "Keeps a value under a name of the scenario. The port goes before the field.",
            Ports = [In, new("value", Value, Input), Next],
            Parameters = [new("variable", ParameterKind.ScenarioVariable, IsRequired: true), new("value", ParameterKind.Value)],
        },
    ];

    private static IEnumerable<NodeType> Lots() =>
    [
        new()
        {
            Key = "lot.units",
            Summary = "Goes through the body once for each unit of the lot that the machine has, and then on.",
            Ports = [In, new("body", Flow, Output), new("done", Flow, Output)],
            Parameters = [new("which", ParameterKind.Choice) { Choices = ["good", "all"], Default = "good" }],
            Past = "done",
            NeedsLot = true,
        },
        new()
        {
            Key = "lot.scan",
            Summary = "Draws the 2D code of the unit and reads it, as the camera of a machine does. Some of them cannot be read.",
            Ports = [In, new("read", Flow, Output), new("unreadable", Flow, Output) { IsTrouble = true }, new("code", Value, Output)],
            Parameters = [new("symbol", ParameterKind.Choice) { Choices = ["data-matrix", "qr"], Default = "data-matrix" }, new("percent", ParameterKind.Number) { Default = 0 }],
            Past = "read",
            NeedsLot = true,
        },
        new()
        {
            Key = "lot.reject",
            Summary = "Takes the unit out of the lot because it is bad. The machines after this one do not get it.",
            Ports = [In, Next],
            Parameters = [new("reason", ParameterKind.Text)],
            NeedsLot = true,
        },
    ];

    private static IEnumerable<NodeType> Checking() =>
    [
        new()
        {
            Key = "check.assert",
            Summary = "Ends the scenario as failed if the two values do not compare as they should.",
            Ports = [In, new("left", Value, Input, IsRequired: true), new("right", Value, Input), Next],
            Parameters =
            [
                new("operator", ParameterKind.Choice) { Choices = ["=", "!=", "<", "<=", ">", ">="], Default = "=" },
                new("right", ParameterKind.Value),
            ],
        },
        new()
        {
            Key = "check.expect-message",
            Summary = "Waits until this message is on the link, whether a node sends it or the standard does.",
            NeedsEndpoint = true,
            IsWait = true,
            Side = NodeSide.Either,
            Actor = NodeActor.Nobody,
            Ports = [In, Machine, new("received", Flow, Output), Timeout, Arrived],
            Parameters = [From, new("message", ParameterKind.StreamFunction, IsRequired: true), new("seconds", ParameterKind.Seconds) { Default = 60 }],
        },
        new()
        {
            Key = "check.log",
            Summary = "Writes a line into the trace.",
            Ports = [In, new("value", Value, Input), Next],
            Parameters = [new("text", ParameterKind.Text)],
        },
        new()
        {
            Key = "check.pass",
            Summary = "Ends the scenario as passed.",
            Ports = [In],
        },
        new()
        {
            Key = "check.fail",
            Summary = "Ends the scenario as failed.",
            Ports = [In],
            Parameters = [new("reason", ParameterKind.Text)],
        },
    ];

    private static IEnumerable<NodeType> Data() =>
    [
        new()
        {
            Key = "data.endpoint",
            Summary = "A machine, for the nodes that are about it. Change it here and all of them follow.",
            NeedsEndpoint = true,
            Ports = [new(NodeType.MachinePort, PortKind.Endpoint, Output)],
        },
        new()
        {
            Key = "data.variable",
            Summary = "What a variable of the scenario holds.",
            Ports = [new("value", Value, Output)],
            Parameters = [new("variable", ParameterKind.ScenarioVariable, IsRequired: true)],
        },
        new()
        {
            Key = "data.body",
            Summary = "The item that is the body of a message.",
            Ports = [new("message", Message, Input, IsRequired: true), new("item", Item, Output)],
        },
        new()
        {
            Key = "data.item-at",
            Summary = "An item inside another, by its place: 1.0 is the first in the second.",
            Ports = [new("item", Item, Input, IsRequired: true), new("found", Item, Output), new("value", Value, Output)],
            Parameters = [new("path", ParameterKind.Text, IsRequired: true)],
        },
    ];

    private static IEnumerable<NodeType> Links() =>
    [
        new()
        {
            Key = "link.connect",
            Summary = "Connects the two ends and waits until the link is selected.",
            Messages = "Select",
            NeedsEndpoint = true,
            Ports = [In, Machine, new("selected", Flow, Output), Failed],
        },
        new()
        {
            Key = "link.linktest",
            Summary = "Asks the other end whether it is still there.",
            Messages = "Linktest",
            NeedsEndpoint = true,
            Side = NodeSide.Either,
            Ports = [In, Machine, new("answered", Flow, Output), Timeout],
            Parameters = [From],
        },
        new()
        {
            Key = "link.deselect",
            Summary = "Ends the session and leaves the connection.",
            Messages = "Deselect",
            NeedsEndpoint = true,
            Side = NodeSide.Either,
            Ports = [In, Machine, Next, Failed],
            Parameters = [From],
        },
        new()
        {
            Key = "link.disconnect",
            Summary = "Ends the connection, with a Separate or without a word.",
            Messages = "Separate",
            NeedsEndpoint = true,
            Side = NodeSide.Either,
            Ports = [In, Machine, Next],
            Parameters = [From, new("separate", ParameterKind.Flag) { Default = true }],
        },
    ];

    private static IEnumerable<NodeType> Hosts() =>
    [
        Ask("host.establish-communications", "S1F13", "Asks the machine to begin communicating.", []),
        Ask("host.are-you-there", "S1F1", "Asks the machine who it is.", []),
        Ask("host.request-online", "S1F17", "Asks the machine to go on-line.", []),
        Ask("host.request-offline", "S1F15", "Asks the machine to go off-line.", []),
        Ask(
            "host.send-command",
            "S2F41",
            "Sends a remote command.",
            [new("command", ParameterKind.Command, IsRequired: true), new("parameters", ParameterKind.NamedValues)],
            new PortDefinition("hcack", Value, Output)),
        Ask("host.define-reports", "S2F33", "Defines reports. With none it deletes all of them.", [new("reports", ParameterKind.Reports)]),
        Ask("host.link-events", "S2F35", "Says which reports come with which event.", [new("events", ParameterKind.EventReports, IsRequired: true)]),
        Ask("host.enable-events", "S2F37", "Turns events on or off. With none it is all of them.", [new("events", ParameterKind.Events), Enabled]),
        Ask("host.enable-alarm", "S5F3", "Turns an alarm on or off. Without one it is all of them.", [new("alarm", ParameterKind.Alarm), Enabled]),
        Ask(
            "host.read-status",
            "S1F3",
            "Reads status variables. With none it is all of them.",
            [new("variables", ParameterKind.Variables)],
            new PortDefinition("values", Item, Output)),
        Ask(
            "host.read-constants",
            "S2F13",
            "Reads equipment constants. With none it is all of them.",
            [new("constants", ParameterKind.Constants)],
            new PortDefinition("values", Item, Output)),
        Ask(
            "host.start-trace",
            "S2F23",
            "Has the machine send variables at intervals.",
            [
                new("trace", ParameterKind.Count, IsRequired: true),
                new("seconds", ParameterKind.Seconds, IsRequired: true),
                new("samples", ParameterKind.Count, IsRequired: true) { Least = 1 },
                new("group", ParameterKind.Count) { Least = 1, Default = 1 },
                new("variables", ParameterKind.Variables, IsRequired: true),
            ]),
        Wait("host.wait-for-event", "S6F11", "Waits until the machine reports an event.", new ParameterDefinition("event", ParameterKind.Event, IsRequired: true)),
        Notice("host.on-event", "S6F11", NodeSide.Host, "Begins a way of its own each time the machine reports the event.", [new("event", ParameterKind.Event, IsRequired: true)]),
        Notice("host.on-alarm", "S5F1", NodeSide.Host, "Begins a way of its own each time the machine sets or clears the alarm. Without one it is any of them.", [new("alarm", ParameterKind.Alarm)]),
        Notice("host.on-trace-data", "S6F1", NodeSide.Host, "Begins a way of its own each time trace data arrives.", [new("trace", ParameterKind.Count)]),
    ];

    private static IEnumerable<NodeType> Machines() =>
    [
        Notice(
            "equipment.on-command",
            "S2F41",
            NodeSide.Equipment,
            "Begins a way of its own each time the host sends the command.",
            [new("command", ParameterKind.Command, IsRequired: true), new("hcack", ParameterKind.Count) { Most = 255, Default = 0 }]),
        Do("equipment.trigger-event", "S6F11", "Has the event happen.", [new("event", ParameterKind.Event, IsRequired: true), new("values", ParameterKind.NamedValues)]),
        Do("equipment.set-alarm", "S5F1", "Sets an alarm.", [new("alarm", ParameterKind.Alarm, IsRequired: true)]),
        Do("equipment.clear-alarm", "S5F1", "Clears an alarm.", [new("alarm", ParameterKind.Alarm, IsRequired: true)]),
    ];

    /// <summary>What makes a link fail on purpose. Each is done at once, and strikes when such a message is sent.</summary>
    private static IEnumerable<NodeType> Faults() =>
    [
        Fault("fault.no-reply", "T3", "Keeps an answer back, so that whoever asked waits for T3. Without a message it is the next answer."),
        Fault(
            "fault.late-reply",
            "T3",
            "Sends an answer later than it was given. Without a message it is the next answer.",
            new ParameterDefinition("seconds", ParameterKind.Seconds, IsRequired: true)),
        Fault("fault.corrupt", "S9F7", "Spoils the content of a message, so that nobody can read it. Without one it is the next message."),
        Fault("fault.stall", "T8", "Stops halfway through a message. Nothing gets through behind it, until T8 ends the connection. Without one it is the next message."),
        new()
        {
            Key = "fault.cut-cable",
            Summary = "Cuts the cable, and what is on its way is lost. When nobody notices, it is found out only by Linktest or T3. Connect puts it back.",
            Messages = "Linktest",
            NeedsEndpoint = true,
            Ports = [In, Machine, Next],
            Parameters = [new("noticed", ParameterKind.Flag) { Default = true }],
        },
    ];

    private static NodeType Fault(string key, string messages, string summary, params ValueList<ParameterDefinition> more) => new()
    {
        Key = key,
        Summary = summary,
        Messages = messages,
        NeedsEndpoint = true,
        Side = NodeSide.Either,
        Ports = [In, Machine, Next],
        Parameters = [Culprit, new("message", ParameterKind.StreamFunction), .. more, new("times", ParameterKind.Count) { Least = 1, Default = 1 }],
    };

    private static IEnumerable<NodeType> Messages() =>
    [
        new()
        {
            Key = "message.send",
            Summary = "Sends any message, written as SML here or kept as a template.",
            NeedsEndpoint = true,
            Side = NodeSide.Either,
            Ports = [In, Machine, Next, Timeout, Reply],
            Parameters = [From, new("template", ParameterKind.MessageTemplate), new("sml", ParameterKind.Sml)],
            NeedsOneOf = ["template", "sml"],
        },
        new()
        {
            Key = "message.on",
            Summary = "Begins a way of its own each time this message arrives at the other side. What it answers goes before the standard answer.",
            NeedsEndpoint = true,
            Side = NodeSide.Either,
            Actor = NodeActor.Receiver,
            Ports = [Machine, Next, Arrived],
            Parameters = [From, new("message", ParameterKind.StreamFunction, IsRequired: true)],
        },
        new()
        {
            Key = "message.reply",
            Summary = "Answers a message that arrived.",
            Ports = [In, new("message", Message, Input, IsRequired: true), Next],
            Parameters = [new("template", ParameterKind.MessageTemplate), new("sml", ParameterKind.Sml)],
            NeedsOneOf = ["template", "sml"],
        },
    ];

    /// <summary>What a host asks and a machine answers: done, refused, or no answer in time.</summary>
    private static NodeType Ask(string key, string messages, string summary, ValueList<ParameterDefinition> parameters, params PortDefinition[] results) => new()
    {
        Key = key,
        Summary = summary,
        Messages = messages,
        NeedsEndpoint = true,
        Side = NodeSide.Host,
        Ports = [In, Machine, new("done", Flow, Output), Refused, Timeout, Reply, .. results],
        Parameters = parameters,
    };

    /// <summary>What a machine does by itself.</summary>
    private static NodeType Do(string key, string messages, string summary, ValueList<ParameterDefinition> parameters) => new()
    {
        Key = key,
        Summary = summary,
        Messages = messages,
        NeedsEndpoint = true,
        Side = NodeSide.Equipment,
        Ports = [In, Machine, Next],
        Parameters = parameters,
    };

    /// <summary>What stops until something arrives.</summary>
    private static NodeType Wait(string key, string messages, string summary, ParameterDefinition what) => new()
    {
        Key = key,
        Summary = summary,
        Messages = messages,
        NeedsEndpoint = true,
        Side = NodeSide.Host,
        IsWait = true,
        Ports = [In, Machine, new("received", Flow, Output), Timeout, Arrived],
        Parameters = [what, new("seconds", ParameterKind.Seconds) { Default = 60 }],
    };

    /// <summary>What begins by itself when something arrives.</summary>
    private static NodeType Notice(string key, string messages, NodeSide side, string summary, ValueList<ParameterDefinition> parameters) => new()
    {
        Key = key,
        Summary = summary,
        Messages = messages,
        NeedsEndpoint = true,
        Side = side,
        Ports = [Machine, Next, Arrived],
        Parameters = parameters,
    };

    private static int BranchesOf(Node node)
        => node["branches"] is NumberValue { Number: >= 2 and <= MostBranches } number ? (int)number.Number : 2;
}
