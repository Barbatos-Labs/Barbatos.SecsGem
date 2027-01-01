// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Shapes;

/// <summary>Reads what is written in the words of the files. What does not fit is a <see cref="FormatException"/> that says why.</summary>
internal static class FromShape
{
    public static EquipmentDefinition Definition(EquipmentFile file) => new()
    {
        Model = file.Model,
        Revision = file.Revision,
        Variables = Map(file.Variables, variable => new VariableDefinition
        {
            Id = variable.Id,
            Name = variable.Name,
            Kind = variable.Kind,
            Units = variable.Units ?? string.Empty,
            Format = variable.Format,
            Value = variable.Value,
        }),
        Constants = Map(file.Constants, constant => new ConstantDefinition
        {
            Id = constant.Id,
            Name = constant.Name,
            Units = constant.Units ?? string.Empty,
            Format = constant.Format,
            Value = constant.Value,
            Minimum = constant.Minimum,
            Maximum = constant.Maximum,
            IsReadOnly = constant.IsReadOnly,
        }),
        Events = Map(file.Events, @event => new EventDefinition
        {
            Id = @event.Id,
            Name = @event.Name,
            Variables = @event.Variables.ToValueList(),
            IsEnabledByDefault = @event.IsEnabledByDefault,
        }),
        Reports = Map(file.Reports, report => new ReportDefinition { Id = report.Id, Variables = report.Variables.ToValueList() }),
        Alarms = Map(file.Alarms, alarm => new AlarmDefinition
        {
            Id = alarm.Id,
            Text = alarm.Text,
            SetEvent = alarm.SetEvent,
            ClearEvent = alarm.ClearEvent,
            IsEnabledByDefault = alarm.IsEnabledByDefault,
        }),
        Commands = Map(file.Commands, command => new CommandDefinition
        {
            Name = command.Name,
            Parameters = Map(command.Parameters, parameter => new CommandParameterDefinition { Name = parameter.Name, Format = parameter.Format }),
            RequiresRemoteControl = command.RequiresRemoteControl,
        }),
    };

    public static Link Link(LinkFile file) => new()
    {
        Id = Id<Link>(file.Id),
        Host = End(file.Host),
        Equipment = End(file.Equipment),
        Transport = file.Tcp is { } tcp ? new TcpTransport { Address = tcp.Address, Port = tcp.Port } : new InMemoryTransport(),
        Timers = new LinkTimers
        {
            T3 = Seconds(file.Timers.T3, LinkTimers.Default.T3),
            T5 = Seconds(file.Timers.T5, LinkTimers.Default.T5),
            T6 = Seconds(file.Timers.T6, LinkTimers.Default.T6),
            T7 = Seconds(file.Timers.T7, LinkTimers.Default.T7),
            T8 = Seconds(file.Timers.T8, LinkTimers.Default.T8),
            LinkTest = Seconds(file.Timers.LinkTest, LinkTimers.Default.LinkTest),
        },
        Delay = Seconds(file.DelaySeconds, default),
    };

    private static LinkEnd End(LinkEndFile file) => new() { Endpoint = Id<Endpoint>(file.Endpoint), DeviceId = file.DeviceId, Mode = file.Mode };

    public static Product Product(Id<Product> id, ProductFile file)
    {
        var usual = new Product { Id = id, Name = Name(file.Name) };

        return usual with
        {
            LotCode = file.LotCode ?? usual.LotCode,
            LotSize = file.LotSize ?? usual.LotSize,
            UnitCode = file.UnitCode ?? usual.UnitCode,
            Share = file.Share ?? usual.Share,
            Route = Map(file.Route, Operation),
        };
    }

    private static Operation Operation(OperationFile file)
    {
        var usual = new Operation { Name = Name(file.Name) };

        return usual with
        {
            Machines = Once(Map(file.Machines, Id<Endpoint>), machine => machine.Value, "machine"),
            Preparation = file.Preparation is { } first ? Id<Scenario>(first) : null,
            Scenario = file.Scenario is { } scenario ? Id<Scenario>(scenario) : null,
            Recipe = file.Recipe ?? usual.Recipe,
            Seconds = file.Seconds ?? usual.Seconds,
            Spread = file.Spread ?? usual.Spread,
            FailRate = file.FailRate ?? usual.FailRate,
            Materials = Map(file.Materials ?? [], material => new Material(Name(material.Name), material.Code, material.Lasts)),
        };
    }

    public static ProductionPlan Plan(PlanFile? file)
    {
        var usual = new ProductionPlan();

        return file is null ? usual : new ProductionPlan
        {
            ReleaseSeconds = file.ReleaseSeconds ?? usual.ReleaseSeconds,
            MostLots = file.MostLots ?? usual.MostLots,
            Lots = file.Lots,
            HotRate = file.HotRate ?? usual.HotRate,
            MoveSeconds = file.MoveSeconds ?? usual.MoveSeconds,
            Seed = file.Seed ?? usual.Seed,
        };
    }

    public static Scenario Scenario(Id<Scenario> id, ScenarioFile file, Dictionary<string, PointFile> layout, Dictionary<string, BoxFile>? notes = null)
    {
        var nodes = Once(Map(file.Nodes, node => Node(node, layout)), node => node.Id.Value, "node");
        var known = nodes.Select(node => node.Id).ToHashSet();

        return new Scenario
        {
            Id = id,
            Name = Name(file.Name),
            Variables = Once(
                Map(file.Variables, variable => new ScenarioVariable(Name(variable.Name), variable.Value)),
                variable => variable.Name,
                "variable"),
            Nodes = nodes,
            Edges = Map(file.Edges, edge => new Edge(Port(edge.From), Port(edge.To))),

            // A group is a title over what is there. That a node of it is gone needs nobody's attention.
            Groups = Once(
                Map(file.Groups, Group).Map(group => group with { Nodes = group.Nodes.RemoveAll(node => !known.Contains(node)) }),
                group => group.Id.Value,
                "group"),
            Notes = Once(
                Map(file.Notes ?? [], note => Note(note, notes?.GetValueOrDefault(note.Id)))
                    .Map(note => note.Node is { } node && !known.Contains(node) ? note with { Node = null } : note),
                note => note.Id.Value,
                "note"),
        };
    }

    public static NodeGroup Group(GroupFile file) => new()
    {
        Id = Id<NodeGroup>(file.Id),
        Title = Name(file.Title),
        Nodes = Map(file.Nodes, Id<Node>),
        Colour = file.Colour ?? CanvasColour.Grey,
        IsCollapsed = file.IsCollapsed ?? false,
    };

    public static Note Note(NoteFile file, BoxFile? box)
    {
        var note = new Note
        {
            Id = Id<Note>(file.Id),
            Text = file.Text,
            Colour = file.Colour ?? CanvasColour.Yellow,
            Node = file.Node is null ? null : Id<Node>(file.Node),
        };

        return box is null ? note : note with { Position = new CanvasPoint(box.X, box.Y), Width = box.Width, Height = box.Height };
    }

    public static Node Node(NodeFile file, Dictionary<string, PointFile> layout) => new()
    {
        Id = Id<Node>(file.Id),
        Type = file.Type,
        TypeVersion = file.TypeVersion,
        Endpoint = file.Endpoint is null ? null : Id<Endpoint>(file.Endpoint),
        Parameters = file.Parameters switch
        {
            null => [],
            GroupValue group => group.Fields,
            _ => throw new FormatException($"The parameters of the node '{file.Id}' are not a group."),
        },
        IsDisabled = file.IsDisabled ?? false,
        Comment = file.Comment ?? string.Empty,
        Position = layout.GetValueOrDefault(file.Id) is { } point ? new CanvasPoint(point.X, point.Y) : default,
    };

    public static CustomerProfile Customer(Id<CustomerProfile> id, CustomerFile file) => new()
    {
        Id = id,
        Name = Name(file.Name),
        Endpoints = Map(file.Endpoints, (endpoint, change) => new EndpointOverride
        {
            Endpoint = Id<Endpoint>(endpoint),
            Drive = change.Drive,
            Model = change.Model,
            Revision = change.Revision,
            Numbers = new Renumbering
            {
                Variables = Renamed(change.Variables),
                Constants = Renamed(change.Constants),
                Events = Renamed(change.Events),
                Reports = Renamed(change.Reports),
                Alarms = Renamed(change.Alarms),
                Commands = Renamed(change.Commands),
            },
        }),
        Links = Map(file.Links, (link, change) => new LinkOverride
        {
            Link = Id<Link>(link),
            HostMode = change.HostMode,
            EquipmentMode = change.EquipmentMode,
            HostDeviceId = change.HostDeviceId,
            EquipmentDeviceId = change.EquipmentDeviceId,
            Transport = (change.Tcp, change.IsInMemory) switch
            {
                ({ } tcp, null or false) => new TcpTransport { Address = tcp.Address, Port = tcp.Port },
                (null, true) => new InMemoryTransport(),
                (null, null) => null,
                _ => throw new FormatException($"The link '{link}' is a TCP connection or a cable in memory, and not both or neither."),
            },
            T3 = Time(change.Timers?.T3),
            T5 = Time(change.Timers?.T5),
            T6 = Time(change.Timers?.T6),
            T7 = Time(change.Timers?.T7),
            T8 = Time(change.Timers?.T8),
            LinkTest = Time(change.Timers?.LinkTest),
            Delay = Time(change.DelaySeconds),
        }),
        Nodes = Map(file.Scenarios, (scenario, nodes) => (Id: Id<Scenario>(scenario), Nodes: nodes)).SelectMany(scenario => Map(scenario.Nodes, (node, change) => new NodeOverride
        {
            Scenario = scenario.Id,
            Node = Id<Node>(node),
            IsDisabled = change.IsDisabled,
            Fields = [.. (change.Parameters ?? []).Select(field => new FieldOverride(field.Key, field.Value)), .. (change.Emptied ?? []).Select(name => new FieldOverride(name, null))],
        })).ToValueList(),
    };

    public static PortRef Port(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);

        return dot < 0 || dot == text.Length - 1
            ? throw new FormatException($"'{text}' is not a port: it is written as node.port.")
            : new PortRef(Id<Node>(text[..dot]), text[(dot + 1)..]);
    }

    public static Id<T> Id<T>(string text)
        => Domain.Id<T>.TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is not an identifier: {Domain.Id<T>.Rule}");

    public static string Name(string text)
        => SimulationProject.IsName(text) ? text : throw new FormatException($"'{text}' is not a name: 1 to 120 letters in one line.");

    private static ValueList<Renamed<T>> Renamed<T>(Dictionary<T, T>? changes)
        where T : IComparable<T>, IEquatable<T>
        => (changes ?? []).Select(change => new Renamed<T>(change.Key, change.Value ?? throw new FormatException($"There is no name for '{change.Key}'."))).ToValueList();

    private static ValueList<TResult> Map<T, TResult>(Dictionary<string, T>? items, Func<string, T, TResult> read)
        => (items ?? []).Select(item => item.Value is null ? throw new FormatException($"There is nothing about '{item.Key}'.") : read(item.Key, item.Value)).ToValueList();

    private static TimeSpan? Time(decimal? seconds) => seconds is null ? null : Seconds(seconds, default);

    private static TimeSpan Seconds(decimal? seconds, TimeSpan otherwise)
    {
        if (seconds is not { } given)
        {
            return otherwise;
        }

        return Math.Abs(given) <= (decimal)TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerSecond
            ? new TimeSpan((long)(given * TimeSpan.TicksPerSecond))
            : throw new FormatException($"{given.ToString(CultureInfo.InvariantCulture)} is too many seconds.");
    }

    public static ValueList<TResult> Map<T, TResult>(T[] items, Func<T, TResult> read)
        => items.Select(item => item is null ? throw new FormatException("There is a null in a list.") : read(item)).ToValueList();

    public static ValueList<T> Once<T>(ValueList<T> items, Func<T, string> id, string what)
        => items.GroupBy(id, StringComparer.Ordinal).FirstOrDefault(same => same.Skip(1).Any()) is { } twice
            ? throw new FormatException($"There are two of the {what} '{twice.Key}'.")
            : items;
}
