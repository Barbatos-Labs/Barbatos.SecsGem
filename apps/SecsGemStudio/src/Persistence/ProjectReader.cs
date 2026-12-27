// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using System.Text.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;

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
                    Name = Name(file.Name),
                    Endpoints = Once(Map(file.Endpoints, endpoint => ReadEndpoint(endpoint, layout)), endpoint => endpoint.Id.Value, "endpoint"),
                    Links = Once(Map(file.Links, ReadLink), link => link.Id.Value, "link"),
                };
            }
        });

        var scenarios = new List<Scenario>();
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
                        scenarios.Add(ReadScenario(id, file, layout.Scenarios.GetValueOrDefault(id.Value) ?? []));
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
            : project with { Scenarios = scenarios.ToValueList(), Messages = messages.ToValueList() };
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
        var id = Id<Endpoint>(file.Id);
        var place = layout.Endpoints.GetValueOrDefault(file.Id);

        return new Endpoint
        {
            Id = id,
            Name = Name(file.Name),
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
                definition = ReadDefinition(file);
            }
        });

        return definition;
    }

    private static EquipmentDefinition ReadDefinition(EquipmentFile file) => new()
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

    private static Link ReadLink(LinkFile file) => new()
    {
        Id = Id<Link>(file.Id),
        Host = ReadEnd(file.Host),
        Equipment = ReadEnd(file.Equipment),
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

    private static LinkEnd ReadEnd(LinkEndFile file) => new() { Endpoint = Id<Endpoint>(file.Endpoint), DeviceId = file.DeviceId, Mode = file.Mode };

    private static Scenario ReadScenario(Id<Scenario> id, ScenarioFile file, Dictionary<string, PointFile> layout)
    {
        var nodes = Once(Map(file.Nodes, node => ReadNode(node, layout)), node => node.Id.Value, "node");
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
                Map(file.Groups, group => new NodeGroup
                {
                    Id = Id<NodeGroup>(group.Id),
                    Title = Name(group.Title),
                    Nodes = Map(group.Nodes, Id<Node>).RemoveAll(node => !known.Contains(node)),
                }),
                group => group.Id.Value,
                "group"),
        };
    }

    private static Node ReadNode(NodeFile file, Dictionary<string, PointFile> layout) => new()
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

    private static PortRef Port(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);

        return dot < 0 || dot == text.Length - 1
            ? throw new FormatException($"'{text}' is not a port: it is written as node.port.")
            : new PortRef(Id<Node>(text[..dot]), text[(dot + 1)..]);
    }

    private static Id<T> Id<T>(string text)
        => Domain.Id<T>.TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is not an identifier: {Domain.Id<T>.Rule}");

    private static Id<T> FromFileName<T>(string path) => Id<T>(Path.GetFileNameWithoutExtension(path));

    private static string Name(string text)
        => SimulationProject.IsName(text) ? text : throw new FormatException($"'{text}' is not a name: 1 to 120 letters in one line.");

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

    private static ValueList<TResult> Map<T, TResult>(T[] items, Func<T, TResult> read)
        => items.Select(item => item is null ? throw new FormatException("There is a null in a list.") : read(item)).ToValueList();

    private static ValueList<T> Once<T>(ValueList<T> items, Func<T, string> id, string what)
        => items.GroupBy(id, StringComparer.Ordinal).FirstOrDefault(same => same.Skip(1).Any()) is { } twice
            ? throw new FormatException($"There are two of the {what} '{twice.Key}'.")
            : items;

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
