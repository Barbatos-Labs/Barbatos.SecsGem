// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using System.Text.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Turns a project into its files.</summary>
internal static class ProjectWriter
{
    /// <summary>Makes the files, in the order they are to be written in.</summary>
    /// <remarks>
    /// <c>project.json</c> is the last one. A folder that got only half of a new project is then no project yet,
    /// and not one that lacks something.
    /// </remarks>
    public static List<(string Path, byte[] Content)> Write(SimulationProject project)
    {
        var files = new List<(string Path, byte[] Content)>();

        foreach (var machine in project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment))
        {
            files.Add((ProjectFiles.Equipment(machine.Id.Value), Json(File(machine.Definition))));
        }

        foreach (var scenario in project.Scenarios)
        {
            files.Add((ProjectFiles.Scenario(scenario.Id.Value), Json(File(scenario))));
        }

        foreach (var message in project.Messages)
        {
            files.Add((ProjectFiles.Message(message.Id.Value), Encoding.UTF8.GetBytes(message.Sml)));
        }

        files.Add((ProjectFiles.Layout, Json(Layout(project))));
        files.Add((ProjectFiles.Project, Json(File(project))));
        return files;
    }

    private static byte[] Json<T>(T file) => [.. JsonSerializer.SerializeToUtf8Bytes(file, ProjectFiles.Json), (byte)'\n'];

    private static ProjectFile File(SimulationProject project) => new()
    {
        SchemaVersion = ProjectFiles.SchemaVersion,
        Id = project.Id,
        Name = project.Name,
        Endpoints = [.. project.Endpoints.Select(endpoint => new EndpointFile
        {
            Id = endpoint.Id.Value,
            Name = endpoint.Name,
            Role = endpoint.Role,
            Drive = endpoint.Drive,
            Archetype = endpoint.Archetype,
        })],
        Links = [.. project.Links.Select(File)],
    };

    private static LinkFile File(Link link) => new()
    {
        Id = link.Id.Value,
        Host = File(link.Host),
        Equipment = File(link.Equipment),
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

    private static LinkEndFile File(LinkEnd end) => new() { Endpoint = end.Endpoint.Value, DeviceId = end.DeviceId, Mode = end.Mode };

    private static EquipmentFile File(EquipmentDefinition definition) => new()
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

    private static ScenarioFile File(Scenario scenario) => new()
    {
        Name = scenario.Name,
        Variables = [.. scenario.Variables.Select(variable => new VariableValueFile { Name = variable.Name, Value = variable.Value })],
        Nodes = [.. scenario.Nodes.Select(node => new NodeFile
        {
            Id = node.Id.Value,
            Type = node.Type,
            TypeVersion = node.TypeVersion,
            Endpoint = node.Endpoint?.Value,
            Parameters = node.Parameters.Count == 0 ? null : new GroupValue(node.Parameters),
            IsDisabled = node.IsDisabled ? true : null,
            Comment = OrNothing(node.Comment),
        })],
        Edges = [.. scenario.Edges.Select(edge => new EdgeFile { From = edge.From.ToString(), To = edge.To.ToString() })],
        Groups = [.. scenario.Groups.Select(group => new GroupFile
        {
            Id = group.Id.Value,
            Title = group.Title,
            Nodes = [.. group.Nodes.Select(node => node.Value)],
        })],
    };

    private static LayoutFile Layout(SimulationProject project) => new()
    {
        Endpoints = project.Endpoints.ToDictionary(
            endpoint => endpoint.Id.Value,
            endpoint => new PlaceFile(endpoint.Placement.X, endpoint.Placement.Z, endpoint.Placement.Rotation)),
        Scenarios = project.Scenarios.ToDictionary(
            scenario => scenario.Id.Value,
            scenario => scenario.Nodes.ToDictionary(node => node.Id.Value, node => new PointFile(node.Position.X, node.Position.Y))),
    };

    private static decimal Seconds(TimeSpan time) => (decimal)time.Ticks / TimeSpan.TicksPerSecond;

    private static string? OrNothing(string text) => text.Length == 0 ? null : text;
}
