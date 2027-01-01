// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using System.Text.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Shapes;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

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
            files.Add((ProjectFiles.Equipment(machine.Id.Value), Json(ToShape.Of(machine.Definition))));
        }

        foreach (var scenario in project.Scenarios)
        {
            files.Add((ProjectFiles.Scenario(scenario.Id.Value), Json(ToShape.Of(scenario))));
        }

        foreach (var product in project.Products)
        {
            files.Add((ProjectFiles.Product(product.Id.Value), Json(ToShape.Of(product))));
        }

        foreach (var customer in project.Customers)
        {
            files.Add((ProjectFiles.Customer(customer.Id.Value), Json(ToShape.Of(customer))));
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
        Links = [.. project.Links.Select(ToShape.Of)],
        Plan = project.Products.Count == 0 && project.Plan == new ProductionPlan() ? null : ToShape.Of(project.Plan),
    };

    private static LayoutFile Layout(SimulationProject project) => new()
    {
        Endpoints = project.Endpoints.ToDictionary(
            endpoint => endpoint.Id.Value,
            endpoint => new PlaceFile(endpoint.Placement.X, endpoint.Placement.Z, endpoint.Placement.Rotation)),
        Scenarios = project.Scenarios.ToDictionary(
            scenario => scenario.Id.Value,
            scenario => scenario.Nodes.ToDictionary(node => node.Id.Value, node => new PointFile(node.Position.X, node.Position.Y))),
        Notes = project.Scenarios.All(scenario => scenario.Notes.Count == 0) ? null : project.Scenarios.Where(scenario => scenario.Notes.Count > 0).ToDictionary(
            scenario => scenario.Id.Value,
            scenario => scenario.Notes.ToDictionary(note => note.Id.Value, note => new BoxFile(note.Position.X, note.Position.Y, note.Width, note.Height))),
    };
}
