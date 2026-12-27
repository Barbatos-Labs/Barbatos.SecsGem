// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Equipment;

/// <summary>Whether a variable can be asked for at any time.</summary>
public enum VariableKind
{
    /// <summary>It always has a value, and a host may ask for it with S1F3.</summary>
    Status,

    /// <summary>It belongs to an event, and means something only in the report of that event.</summary>
    Data,
}

/// <summary>A status variable or a data variable.</summary>
public sealed record VariableDefinition
{
    /// <summary>Gets the VID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets which of the two it is.</summary>
    public VariableKind Kind { get; init; }

    /// <summary>Gets its unit.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets how it is sent.</summary>
    public required ItemFormat Format { get; init; }

    /// <summary>Gets what it is when a run begins, or nothing for an empty item.</summary>
    public ParameterValue? Value { get; init; }
}

/// <summary>An equipment constant, which a host may read and set.</summary>
public sealed record ConstantDefinition
{
    /// <summary>Gets the ECID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its unit.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets how it is sent.</summary>
    public required ItemFormat Format { get; init; }

    /// <summary>Gets what it is when a run begins.</summary>
    public required ParameterValue Value { get; init; }

    /// <summary>Gets the least a host may set, if there is one.</summary>
    public decimal? Minimum { get; init; }

    /// <summary>Gets the most a host may set, if there is one.</summary>
    public decimal? Maximum { get; init; }

    /// <summary>Gets a value indicating whether a host may only read it.</summary>
    public bool IsReadOnly { get; init; }
}

/// <summary>A collection event.</summary>
public sealed record EventDefinition
{
    /// <summary>Gets the CEID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the variables that mean something when it happens.</summary>
    public ValueList<uint> Variables { get; init; } = [];

    /// <summary>Gets a value indicating whether it is reported before the host says otherwise.</summary>
    public bool IsEnabledByDefault { get; init; } = true;
}

/// <summary>An alarm.</summary>
public sealed record AlarmDefinition
{
    /// <summary>Gets the ALID.</summary>
    public required ulong Id { get; init; }

    /// <summary>Gets its text.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the event that says it was set, if one does.</summary>
    public uint? SetEvent { get; init; }

    /// <summary>Gets the event that says it was cleared, if one does.</summary>
    public uint? ClearEvent { get; init; }

    /// <summary>Gets a value indicating whether it is reported before the host says otherwise.</summary>
    public bool IsEnabledByDefault { get; init; } = true;
}

/// <summary>A parameter of a remote command.</summary>
public sealed record CommandParameterDefinition
{
    /// <summary>Gets the CPNAME.</summary>
    public required string Name { get; init; }

    /// <summary>Gets how its value is sent.</summary>
    public required ItemFormat Format { get; init; }
}

/// <summary>A remote command.</summary>
public sealed record CommandDefinition
{
    /// <summary>Gets the RCMD.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the parameters it takes.</summary>
    public ValueList<CommandParameterDefinition> Parameters { get; init; } = [];

    /// <summary>Gets a value indicating whether the machine takes it only while the host has control.</summary>
    public bool RequiresRemoteControl { get; init; } = true;
}

/// <summary>A report the machine has before a host defines any.</summary>
public sealed record ReportDefinition
{
    /// <summary>Gets the RPTID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets what is in it, in this order.</summary>
    public ValueList<uint> Variables { get; init; } = [];
}

/// <summary>What a machine has, as its GEM manual lists it.</summary>
public sealed record EquipmentDefinition
{
    /// <summary>Gets the machine that has nothing.</summary>
    public static EquipmentDefinition Empty { get; } = new();

    /// <summary>Gets the model it says it is, MDLN.</summary>
    public string Model { get; init; } = string.Empty;

    /// <summary>Gets the version it says it has, SOFTREV.</summary>
    public string Revision { get; init; } = string.Empty;

    /// <summary>Gets the status variables and the data variables.</summary>
    public ValueList<VariableDefinition> Variables { get; init; } = [];

    /// <summary>Gets the equipment constants.</summary>
    public ValueList<ConstantDefinition> Constants { get; init; } = [];

    /// <summary>Gets the collection events.</summary>
    public ValueList<EventDefinition> Events { get; init; } = [];

    /// <summary>Gets the reports it has before a host defines any.</summary>
    public ValueList<ReportDefinition> Reports { get; init; } = [];

    /// <summary>Gets the alarms.</summary>
    public ValueList<AlarmDefinition> Alarms { get; init; } = [];

    /// <summary>Gets the remote commands.</summary>
    public ValueList<CommandDefinition> Commands { get; init; } = [];
}
