// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;

namespace Barbatos.SecsGemStudio.Persistence;

// What is in the files of schema 1. These are not the records of the domain, so that a change there does not
// change the files without anybody noticing. What has no default has to be in the file.

/// <summary><c>project.json</c>.</summary>
internal sealed record ProjectFile
{
    public required int SchemaVersion { get; init; }

    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public EndpointFile[] Endpoints { get; init; } = [];

    public LinkFile[] Links { get; init; } = [];
}

internal sealed record EndpointFile
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required EndpointRole Role { get; init; }

    public EndpointDrive Drive { get; init; }

    public EndpointArchetype Archetype { get; init; }
}

internal sealed record LinkFile
{
    public required string Id { get; init; }

    public required LinkEndFile Host { get; init; }

    public required LinkEndFile Equipment { get; init; }

    /// <summary>Gets the TCP connection, or nothing for a cable inside Studio.</summary>
    public TcpFile? Tcp { get; init; }

    public TimersFile Timers { get; init; } = new();

    public decimal DelaySeconds { get; init; }
}

internal sealed record LinkEndFile
{
    public required string Endpoint { get; init; }

    public ushort DeviceId { get; init; }

    public required ConnectionMode Mode { get; init; }
}

internal sealed record TcpFile
{
    public required string Address { get; init; }

    public required int Port { get; init; }
}

/// <summary>Seconds. What is not in the file is what the domain has.</summary>
internal sealed record TimersFile
{
    public decimal? T3 { get; init; }

    public decimal? T5 { get; init; }

    public decimal? T6 { get; init; }

    public decimal? T7 { get; init; }

    public decimal? T8 { get; init; }

    public decimal? LinkTest { get; init; }
}

/// <summary><c>equipment/&lt;id&gt;.json</c>.</summary>
internal sealed record EquipmentFile
{
    public string Model { get; init; } = string.Empty;

    public string Revision { get; init; } = string.Empty;

    public VariableFile[] Variables { get; init; } = [];

    public ConstantFile[] Constants { get; init; } = [];

    public EventFile[] Events { get; init; } = [];

    public ReportFile[] Reports { get; init; } = [];

    public AlarmFile[] Alarms { get; init; } = [];

    public CommandFile[] Commands { get; init; } = [];
}

internal sealed record VariableFile
{
    public required uint Id { get; init; }

    public required string Name { get; init; }

    public VariableKind Kind { get; init; }

    public string? Units { get; init; }

    public required ItemFormat Format { get; init; }

    public ParameterValue? Value { get; init; }
}

internal sealed record ConstantFile
{
    public required uint Id { get; init; }

    public required string Name { get; init; }

    public string? Units { get; init; }

    public required ItemFormat Format { get; init; }

    public required ParameterValue Value { get; init; }

    public decimal? Minimum { get; init; }

    public decimal? Maximum { get; init; }

    public bool IsReadOnly { get; init; }
}

internal sealed record EventFile
{
    public required uint Id { get; init; }

    public required string Name { get; init; }

    public uint[] Variables { get; init; } = [];

    public bool IsEnabledByDefault { get; init; } = true;
}

internal sealed record ReportFile
{
    public required uint Id { get; init; }

    public uint[] Variables { get; init; } = [];
}

internal sealed record AlarmFile
{
    public required ulong Id { get; init; }

    public required string Text { get; init; }

    public uint? SetEvent { get; init; }

    public uint? ClearEvent { get; init; }

    public bool IsEnabledByDefault { get; init; } = true;
}

internal sealed record CommandFile
{
    public required string Name { get; init; }

    public CommandParameterFile[] Parameters { get; init; } = [];

    public bool RequiresRemoteControl { get; init; } = true;
}

internal sealed record CommandParameterFile
{
    public required string Name { get; init; }

    public required ItemFormat Format { get; init; }
}

/// <summary><c>scenarios/&lt;id&gt;.json</c>.</summary>
internal sealed record ScenarioFile
{
    public required string Name { get; init; }

    public VariableValueFile[] Variables { get; init; } = [];

    public NodeFile[] Nodes { get; init; } = [];

    public EdgeFile[] Edges { get; init; } = [];

    public GroupFile[] Groups { get; init; } = [];
}

internal sealed record VariableValueFile
{
    public required string Name { get; init; }

    public required ParameterValue Value { get; init; }
}

internal sealed record NodeFile
{
    public required string Id { get; init; }

    public required string Type { get; init; }

    public int TypeVersion { get; init; } = 1;

    public string? Endpoint { get; init; }

    public ParameterValue? Parameters { get; init; }

    public bool? IsDisabled { get; init; }

    public string? Comment { get; init; }
}

/// <summary>The two ports, as <c>node.port</c>. No identifier has a dot in it, and a port may.</summary>
internal sealed record EdgeFile
{
    public required string From { get; init; }

    public required string To { get; init; }
}

internal sealed record GroupFile
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public string[] Nodes { get; init; } = [];
}

/// <summary><c>layout.json</c>: where things are, apart from what they are.</summary>
/// <remarks>
/// Somebody who only tidies up changes this file and no other, and two people who did so can take either.
/// </remarks>
internal sealed record LayoutFile
{
    public Dictionary<string, PlaceFile> Endpoints { get; init; } = [];

    public Dictionary<string, Dictionary<string, PointFile>> Scenarios { get; init; } = [];
}

internal sealed record PlaceFile(double X, double Z, double Rotation = 0);

internal sealed record PointFile(double X, double Y);
