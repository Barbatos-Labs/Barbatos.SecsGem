// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;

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

    private static decimal Seconds(TimeSpan time) => (decimal)time.Ticks / TimeSpan.TicksPerSecond;

    private static string? OrNothing(string text) => text.Length == 0 ? null : text;
}
