// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Shapes;

/// <summary>Says what is in a project in the words of the files.</summary>
internal static class ToShape
{
    public static LinkFile Of(Link link) => new()
    {
        Id = link.Id.Value,
        Host = Of(link.Host),
        Equipment = Of(link.Equipment),
        Tcp = link.Transport switch
        {
            TcpTransport tcp => new TcpFile { Address = tcp.Address, Port = tcp.Port },
            InMemoryTransport => null,
            _ => throw new ArgumentOutOfRangeException(nameof(link), link.Transport, "Nobody wrote how this is saved."),
        },
        Timers = new TimersFile
        {
            T3 = Seconds(link.Timers.T3),
            T5 = Seconds(link.Timers.T5),
            T6 = Seconds(link.Timers.T6),
            T7 = Seconds(link.Timers.T7),
            T8 = Seconds(link.Timers.T8),
            LinkTest = Seconds(link.Timers.LinkTest),
        },
        DelaySeconds = Seconds(link.Delay),
    };

    private static LinkEndFile Of(LinkEnd end) => new() { Endpoint = end.Endpoint.Value, DeviceId = end.DeviceId, Mode = end.Mode };

    public static EquipmentFile Of(EquipmentDefinition definition) => new()
    {
        Model = definition.Model,
        Revision = definition.Revision,
        Variables = [.. definition.Variables.Select(variable => new VariableFile
        {
            Id = variable.Id,
            Name = variable.Name,
            Kind = variable.Kind,
            Units = OrNothing(variable.Units),
            Format = variable.Format,
            Value = variable.Value,
        })],
        Constants = [.. definition.Constants.Select(constant => new ConstantFile
        {
            Id = constant.Id,
            Name = constant.Name,
            Units = OrNothing(constant.Units),
            Format = constant.Format,
            Value = constant.Value,
            Minimum = constant.Minimum,
            Maximum = constant.Maximum,
            IsReadOnly = constant.IsReadOnly,
        })],
        Events = [.. definition.Events.Select(@event => new EventFile
        {
            Id = @event.Id,
            Name = @event.Name,
            Variables = [.. @event.Variables],
            IsEnabledByDefault = @event.IsEnabledByDefault,
        })],
        Reports = [.. definition.Reports.Select(report => new ReportFile { Id = report.Id, Variables = [.. report.Variables] })],
        Alarms = [.. definition.Alarms.Select(alarm => new AlarmFile
        {
            Id = alarm.Id,
            Text = alarm.Text,
            SetEvent = alarm.SetEvent,
            ClearEvent = alarm.ClearEvent,
            IsEnabledByDefault = alarm.IsEnabledByDefault,
        })],
        Commands = [.. definition.Commands.Select(command => new CommandFile
        {
            Name = command.Name,
            Parameters = [.. command.Parameters.Select(parameter => new CommandParameterFile { Name = parameter.Name, Format = parameter.Format })],
            RequiresRemoteControl = command.RequiresRemoteControl,
        })],
    };

    public static ProductFile Of(Product product) => new()
    {
        Name = product.Name,
        LotCode = product.LotCode,
        LotSize = product.LotSize,
        UnitCode = product.UnitCode,
        Share = product.Share,
        Route = [.. product.Route.Select(step => new OperationFile
        {
            Name = step.Name,
            Machines = [.. step.Machines.Select(machine => machine.Value)],
            Preparation = step.Preparation?.Value,
            Scenario = step.Scenario?.Value,
            Recipe = OrNothing(step.Recipe),
            Seconds = step.Seconds,
            Spread = step.Spread == 0 ? null : step.Spread,
            FailRate = step.FailRate == 0 ? null : step.FailRate,
            Materials = step.Materials.Count == 0 ? null : [.. step.Materials.Select(material => new MaterialFile { Name = material.Name, Code = material.Code, Lasts = material.Lasts })],
        })],
    };

    public static PlanFile Of(ProductionPlan plan) => new()
    {
        ReleaseSeconds = plan.ReleaseSeconds,
        MostLots = plan.MostLots,
        Lots = plan.Lots,
        HotRate = plan.HotRate,
        MoveSeconds = plan.MoveSeconds,
        Seed = plan.Seed,
    };

    public static ScenarioFile Of(Scenario scenario) => new()
    {
        Name = scenario.Name,
        Variables = [.. scenario.Variables.Select(variable => new VariableValueFile { Name = variable.Name, Value = variable.Value })],
        Nodes = [.. scenario.Nodes.Select(Of)],
        Edges = [.. scenario.Edges.Select(edge => new EdgeFile { From = edge.From.ToString(), To = edge.To.ToString() })],
        Groups = [.. scenario.Groups.Select(group => new GroupFile
        {
            Id = group.Id.Value,
            Title = group.Title,
            Nodes = [.. group.Nodes.Select(node => node.Value)],
            Colour = group.Colour == CanvasColour.Grey ? null : group.Colour,
            IsCollapsed = group.IsCollapsed ? true : null,
        })],
        Notes = scenario.Notes.Count == 0 ? null : [.. scenario.Notes.Select(note => new NoteFile
        {
            Id = note.Id.Value,
            Text = note.Text,
            Colour = note.Colour == CanvasColour.Yellow ? null : note.Colour,
            Node = note.Node?.Value,
        })],
    };

    public static NodeFile Of(Node node) => new()
    {
        Id = node.Id.Value,
        Type = node.Type,
        TypeVersion = node.TypeVersion,
        Endpoint = node.Endpoint?.Value,
        Parameters = node.Parameters.Count == 0 ? null : new GroupValue(node.Parameters),
        IsDisabled = node.IsDisabled ? true : null,
        Comment = OrNothing(node.Comment),
    };

    public static CustomerFile Of(CustomerProfile customer) => new()
    {
        Name = customer.Name,
        Endpoints = OrNothing(customer.Endpoints.ToDictionary(change => change.Endpoint.Value, change => new EndpointOverrideFile
        {
            Drive = change.Drive,
            Model = change.Model,
            Revision = change.Revision,
            Variables = Of(change.Numbers.Variables),
            Constants = Of(change.Numbers.Constants),
            Events = Of(change.Numbers.Events),
            Reports = Of(change.Numbers.Reports),
            Alarms = Of(change.Numbers.Alarms),
            Commands = Of(change.Numbers.Commands),
        })),
        Links = OrNothing(customer.Links.ToDictionary(change => change.Link.Value, change => new LinkOverrideFile
        {
            HostMode = change.HostMode,
            EquipmentMode = change.EquipmentMode,
            HostDeviceId = change.HostDeviceId,
            EquipmentDeviceId = change.EquipmentDeviceId,
            Tcp = change.Transport is TcpTransport tcp ? new TcpFile { Address = tcp.Address, Port = tcp.Port } : null,
            IsInMemory = change.Transport is InMemoryTransport ? true : null,
            Timers = (change.T3 ?? change.T5 ?? change.T6 ?? change.T7 ?? change.T8 ?? change.LinkTest) is null ? null : new TimersFile
            {
                T3 = Seconds(change.T3),
                T5 = Seconds(change.T5),
                T6 = Seconds(change.T6),
                T7 = Seconds(change.T7),
                T8 = Seconds(change.T8),
                LinkTest = Seconds(change.LinkTest),
            },
            DelaySeconds = Seconds(change.Delay),
        })),
        Scenarios = OrNothing(customer.Nodes.GroupBy(change => change.Scenario).ToDictionary(scenario => scenario.Key.Value, scenario => scenario.ToDictionary(
            change => change.Node.Value,
            change => new NodeOverrideFile
            {
                IsDisabled = change.IsDisabled,
                Parameters = OrNothing(change.Fields.Where(field => field.Value is not null).ToDictionary(field => field.Name, field => field.Value!)),
                Emptied = change.Fields.Where(field => field.Value is null).Select(field => field.Name).ToArray() is { Length: > 0 } emptied ? emptied : null,
            }))),
    };

    private static Dictionary<T, T>? Of<T>(ValueList<Renamed<T>> changes)
        where T : IComparable<T>, IEquatable<T>
        => OrNothing(changes.ToDictionary(change => change.From, change => change.To));

    private static Dictionary<TKey, TValue>? OrNothing<TKey, TValue>(Dictionary<TKey, TValue> items)
        where TKey : notnull
        => items.Count == 0 ? null : items;

    private static decimal? Seconds(TimeSpan? time) => time is { } given ? Seconds(given) : null;

    private static decimal Seconds(TimeSpan time) => (decimal)time.Ticks / TimeSpan.TicksPerSecond;

    private static string? OrNothing(string text) => text.Length == 0 ? null : text;
}
