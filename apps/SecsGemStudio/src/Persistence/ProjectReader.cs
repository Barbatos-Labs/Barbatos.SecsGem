// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using System.Text.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Shapes;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Turns files into a project, or says all that keeps it from doing so.</summary>
/// <remarks>
/// What refers to something that is not there is read as it is: that is what a merge leaves behind, and it can
/// be put right in Studio, where the validator points at it. What has no place in a project, such as two nodes
/// with one identifier, is a problem of the file.
/// </remarks>
/// <param name="files">The content of each file.</param>
internal sealed class ProjectReader(IReadOnlyDictionary<string, byte[]> files)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly List<FileProblem> _problems = [];

    /// <summary>Reads the project.</summary>
    /// <exception cref="ProjectFormatException">It cannot be read.</exception>
    public SimulationProject Read()
    {
        if (!files.ContainsKey(ProjectFiles.Project))
        {
            throw Problem(ProjectFiles.Project, "There is none, so this is no project.");
        }

        // First of all, and by itself: in the files of a newer Studio everything else may be different.
        CheckSchema();

        var layout = files.ContainsKey(ProjectFiles.Layout) ? Parse<LayoutFile>(ProjectFiles.Layout) ?? new LayoutFile() : new LayoutFile();
        SimulationProject? project = null;

        In(ProjectFiles.Project, () =>
        {
            if (Parse<ProjectFile>(ProjectFiles.Project) is { } file)
            {
                project = new SimulationProject
                {
                    Id = file.Id,
                    Name = FromShape.Name(file.Name),
                    Endpoints = FromShape.Once(FromShape.Map(file.Endpoints, endpoint => ReadEndpoint(endpoint, layout)), endpoint => endpoint.Id.Value, "endpoint"),
                    Links = FromShape.Once(FromShape.Map(file.Links, FromShape.Link), link => link.Id.Value, "link"),
                    Plan = FromShape.Plan(file.Plan),
                };
            }
        });

        var scenarios = new List<Scenario>();
        var products = new List<Product>();
        var customers = new List<CustomerProfile>();
        var messages = new List<MessageTemplate>();

        foreach (var path in files.Keys.Order(StringComparer.Ordinal))
        {
            In(path, () =>
            {
                if (path.StartsWith($"{ProjectFiles.ScenarioFolder}/", StringComparison.Ordinal))
                {
                    var id = FromFileName<Scenario>(path);

                    if (Parse<ScenarioFile>(path) is { } file)
                    {
                        scenarios.Add(FromShape.Scenario(id, file, layout.Scenarios.GetValueOrDefault(id.Value) ?? [], layout.Notes?.GetValueOrDefault(id.Value)));
                    }
                }
                else if (path.StartsWith($"{ProjectFiles.ProductFolder}/", StringComparison.Ordinal))
                {
                    var id = FromFileName<Product>(path);

                    if (Parse<ProductFile>(path) is { } file)
                    {
                        products.Add(FromShape.Product(id, file));
                    }
                }
                else if (path.StartsWith($"{ProjectFiles.CustomerFolder}/", StringComparison.Ordinal))
                {
                    var id = FromFileName<CustomerProfile>(path);

                    if (Parse<CustomerFile>(path) is { } file)
                    {
                        customers.Add(FromShape.Customer(id, file));
                    }
                }
                else if (path.StartsWith($"{ProjectFiles.MessageFolder}/", StringComparison.Ordinal))
                {
                    messages.Add(new MessageTemplate { Id = FromFileName<MessageTemplate>(path), Sml = ReadText(path) });
                }
            });
        }

        return _problems.Count > 0 || project is null
            ? throw new ProjectFormatException(_problems.ToValueList())
            : project with { Scenarios = scenarios.ToValueList(), Messages = messages.ToValueList(), Products = products.ToValueList(), Customers = customers.ToValueList() };
    }

    private static ProjectFormatException Problem(string path, string message) => new([new FileProblem(path, message)]);

    private void CheckSchema()
    {
        try
        {
            using var document = JsonDocument.Parse(WithoutMark(files[ProjectFiles.Project]));

            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("schemaVersion", out var schema)
                || schema.ValueKind != JsonValueKind.Number
                || !schema.TryGetInt32(out var version)
                || version < 1)
            {
                throw Problem(ProjectFiles.Project, "It does not say which schema it has, so it is not a project of Studio.");
            }

            if (version > ProjectFiles.SchemaVersion)
            {
                throw Problem(ProjectFiles.Project, $"It has schema {version} and this Studio reads up to {ProjectFiles.SchemaVersion}. A newer Studio made it.");
            }
        }
        catch (JsonException exception)
        {
            throw Problem(ProjectFiles.Project, Describe(exception));
        }
    }

    private Endpoint ReadEndpoint(EndpointFile file, LayoutFile layout)
    {
        var id = FromShape.Id<Endpoint>(file.Id);
        var place = layout.Endpoints.GetValueOrDefault(file.Id);

        return new Endpoint
        {
            Id = id,
            Name = FromShape.Name(file.Name),
            Role = file.Role,
            Drive = file.Drive,
            Archetype = file.Archetype,
            Placement = place is null ? default : new Placement(place.X, place.Z, place.Rotation),
            Definition = file.Role == EndpointRole.Equipment ? ReadDefinition(file.Id) : EquipmentDefinition.Empty,
        };
    }

    private EquipmentDefinition ReadDefinition(string machine)
    {
        var path = ProjectFiles.Equipment(machine);
        var definition = EquipmentDefinition.Empty;

        In(path, () =>
        {
            if (!files.ContainsKey(path))
            {
                throw new FormatException($"There is none, and {ProjectFiles.Project} has the machine '{machine}'.");
            }

            if (Parse<EquipmentFile>(path) is { } file)
            {
                definition = FromShape.Definition(file);
            }
        });

        return definition;
    }

    private static Id<T> FromFileName<T>(string path) => FromShape.Id<T>(Path.GetFileNameWithoutExtension(path));

    /// <summary>Goes on with the next file when one is wrong, so that everything is said at once.</summary>
    private void In(string path, Action read)
    {
        try
        {
            read();
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            _problems.Add(new FileProblem(path, exception.Message));
        }
    }

    private T? Parse<T>(string path)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(WithoutMark(files[path]).Span, ProjectFiles.Json) ?? throw new JsonException("There is nothing in it.");
        }
        catch (JsonException exception)
        {
            _problems.Add(new FileProblem(path, Describe(exception)));
            return null;
        }
    }

    private string ReadText(string path)
    {
        try
        {
            return Utf8.GetString(WithoutMark(files[path]).Span);
        }
        catch (DecoderFallbackException)
        {
            throw new FormatException("It is not UTF-8.");
        }
    }

    /// <summary>Some editors put three bytes in front that say it is UTF-8.</summary>
    private static ReadOnlyMemory<byte> WithoutMark(byte[] content)
        => content.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? content.AsMemory(Encoding.UTF8.Preamble.Length) : content;

    /// <summary>Says what is wrong and where, in the way an editor counts lines.</summary>
    private static string Describe(JsonException exception)
    {
        var message = exception.Message;
        var place = message.IndexOf(" Path: ", StringComparison.Ordinal);
        place = place < 0 ? message.IndexOf(" LineNumber: ", StringComparison.Ordinal) : place;
        message = place < 0 ? message : message[..place];

        return (exception.LineNumber, exception.Path) switch
        {
            ({ } line, { Length: > 1 } path) => $"Line {line + 1}, {path}: {message}",
            ({ } line, _) => $"Line {line + 1}: {message}",
            _ => message,
        };
    }
}
