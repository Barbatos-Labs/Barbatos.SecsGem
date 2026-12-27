// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Machines;

/// <summary>A variable of a machine.</summary>
public sealed partial class VariableRow : DefinitionRow<VariableDefinition>
{
    internal VariableRow(VariableDefinition model)
    {
        (Id, Name, IsData, Units, Format) = ($"{model.Id}", model.Name, model.Kind == VariableKind.Data, model.Units, model.Format);
        Value = ValueInput.Write(model.Value);
    }

    /// <summary>Gets or sets its VID.</summary>
    [ObservableProperty]
    public partial string Id { get; set; }

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets a value indicating whether it has a value only while an event is reported.</summary>
    [ObservableProperty]
    public partial bool IsData { get; set; }

    /// <summary>Gets or sets its units.</summary>
    [ObservableProperty]
    public partial string Units { get; set; }

    /// <summary>Gets or sets its format.</summary>
    [ObservableProperty]
    public partial ItemFormat Format { get; set; }

    /// <summary>Gets or sets what it holds at first.</summary>
    [ObservableProperty]
    public partial string Value { get; set; }

    internal override VariableDefinition? Read()
        => uint.TryParse(Id, out var id) && Name.Trim().Length > 0 && DefinitionValues.TryRead(Format, Value, out var value)
            ? new VariableDefinition { Id = id, Name = Name.Trim(), Kind = IsData ? VariableKind.Data : VariableKind.Status, Units = Units.Trim(), Format = Format, Value = value }
            : null;
}

/// <summary>A constant of a machine.</summary>
public sealed partial class ConstantRow : DefinitionRow<ConstantDefinition>
{
    internal ConstantRow(ConstantDefinition model)
    {
        (Id, Name, Units, Format, IsReadOnly) = ($"{model.Id}", model.Name, model.Units, model.Format, model.IsReadOnly);
        (Value, Minimum, Maximum) = (ValueInput.Write(model.Value), Number(model.Minimum), Number(model.Maximum));
    }

    /// <summary>Gets or sets its ECID.</summary>
    [ObservableProperty]
    public partial string Id { get; set; }

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets its units.</summary>
    [ObservableProperty]
    public partial string Units { get; set; }

    /// <summary>Gets or sets its format.</summary>
    [ObservableProperty]
    public partial ItemFormat Format { get; set; }

    /// <summary>Gets or sets what it holds.</summary>
    [ObservableProperty]
    public partial string Value { get; set; }

    /// <summary>Gets or sets the least that it takes.</summary>
    [ObservableProperty]
    public partial string Minimum { get; set; }

    /// <summary>Gets or sets the most that it takes.</summary>
    [ObservableProperty]
    public partial string Maximum { get; set; }

    /// <summary>Gets or sets a value indicating whether the host cannot change it.</summary>
    [ObservableProperty]
    public partial bool IsReadOnly { get; set; }

    internal override ConstantDefinition? Read()
        => uint.TryParse(Id, out var id)
            && Name.Trim().Length > 0
            && DefinitionValues.TryRead(Format, Value, out var value)
            && value is not null
            && TryNumber(Minimum, out var minimum)
            && TryNumber(Maximum, out var maximum)
            ? new ConstantDefinition { Id = id, Name = Name.Trim(), Units = Units.Trim(), Format = Format, Value = value, Minimum = minimum, Maximum = maximum, IsReadOnly = IsReadOnly }
            : null;

    private static string Number(decimal? number) => number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool TryNumber(string text, out decimal? number)
    {
        number = null;
        return string.IsNullOrWhiteSpace(text) || ValueInput.TryNumber(text, out number);
    }
}

/// <summary>An event of a machine.</summary>
public sealed partial class EventRow : DefinitionRow<EventDefinition>
{
    internal EventRow(EventDefinition model) => (Id, Name, Variables, IsEnabled) = ($"{model.Id}", model.Name, string.Join(", ", model.Variables), model.IsEnabledByDefault);

    /// <summary>Gets or sets its CEID.</summary>
    [ObservableProperty]
    public partial string Id { get; set; }

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets the VIDs that have a value when it happens.</summary>
    [ObservableProperty]
    public partial string Variables { get; set; }

    /// <summary>Gets or sets a value indicating whether it is reported before the host has said anything.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    internal override EventDefinition? Read()
        => uint.TryParse(Id, out var id) && Name.Trim().Length > 0 && TryNumbers(Variables, out var variables)
            ? new EventDefinition { Id = id, Name = Name.Trim(), Variables = variables, IsEnabledByDefault = IsEnabled }
            : null;
}

/// <summary>A report that a machine comes with.</summary>
public sealed partial class ReportRow : DefinitionRow<ReportDefinition>
{
    internal ReportRow(ReportDefinition model) => (Id, Variables) = ($"{model.Id}", string.Join(", ", model.Variables));

    /// <summary>Gets or sets its RPTID.</summary>
    [ObservableProperty]
    public partial string Id { get; set; }

    /// <summary>Gets or sets the VIDs that are in it.</summary>
    [ObservableProperty]
    public partial string Variables { get; set; }

    internal override ReportDefinition? Read()
        => uint.TryParse(Id, out var id) && TryNumbers(Variables, out var variables) ? new ReportDefinition { Id = id, Variables = variables } : null;
}

/// <summary>An alarm of a machine.</summary>
public sealed partial class AlarmRow : DefinitionRow<AlarmDefinition>
{
    internal AlarmRow(AlarmDefinition model)
        => (Id, Text, SetEvent, ClearEvent, IsEnabled) = ($"{model.Id}", model.Text, $"{model.SetEvent}", $"{model.ClearEvent}", model.IsEnabledByDefault);

    /// <summary>Gets or sets its ALID.</summary>
    [ObservableProperty]
    public partial string Id { get; set; }

    /// <summary>Gets or sets what it says.</summary>
    [ObservableProperty]
    public partial string Text { get; set; }

    /// <summary>Gets or sets the CEID of the event that happens when it is set, or nothing.</summary>
    [ObservableProperty]
    public partial string SetEvent { get; set; }

    /// <summary>Gets or sets the CEID of the event that happens when it is cleared, or nothing.</summary>
    [ObservableProperty]
    public partial string ClearEvent { get; set; }

    /// <summary>Gets or sets a value indicating whether it is reported before the host has said anything.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    internal override AlarmDefinition? Read()
        => ulong.TryParse(Id, out var id) && Text.Trim().Length > 0 && TryEvent(SetEvent, out var set) && TryEvent(ClearEvent, out var clear)
            ? new AlarmDefinition { Id = id, Text = Text.Trim(), SetEvent = set, ClearEvent = clear, IsEnabledByDefault = IsEnabled }
            : null;

    private static bool TryEvent(string text, out uint? id)
    {
        id = uint.TryParse(text, out var number) ? number : null;
        return id is not null || string.IsNullOrWhiteSpace(text);
    }
}

/// <summary>A remote command that a machine takes.</summary>
public sealed partial class CommandRow : DefinitionRow<CommandDefinition>
{
    internal CommandRow(CommandDefinition model)
        => (Name, Parameters, NeedsRemote) = (model.Name, string.Join(", ", model.Parameters.Select(parameter => $"{parameter.Name}:{parameter.Format}")), model.RequiresRemoteControl);

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets its parameters, such as "LOTID:Ascii, QTY:U4". Without a format it is text.</summary>
    [ObservableProperty]
    public partial string Parameters { get; set; }

    /// <summary>Gets or sets a value indicating whether it is taken only while the machine is on-line and remote.</summary>
    [ObservableProperty]
    public partial bool NeedsRemote { get; set; }

    internal override CommandDefinition? Read()
    {
        List<CommandParameterDefinition> parameters = [];

        foreach (var part in Parameters.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split(':', 2, StringSplitOptions.TrimEntries);
            var format = ItemFormat.Ascii;

            if (pieces[0].Length == 0 || (pieces.Length == 2 && !Enum.TryParse(pieces[1], ignoreCase: true, out format)))
            {
                return null;
            }

            parameters.Add(new CommandParameterDefinition { Name = pieces[0], Format = format });
        }

        return Name.Trim().Length == 0 ? null : new CommandDefinition { Name = Name.Trim(), Parameters = [.. parameters], RequiresRemoteControl = NeedsRemote };
    }
}

/// <summary>Reads what a variable holds.</summary>
internal static class DefinitionValues
{
    /// <summary>Reads a value for a format. Nothing is null, which a variable may be.</summary>
    public static bool TryRead(ItemFormat format, string text, out ParameterValue? value)
    {
        value = format switch
        {
            _ when text.Length == 0 => null,
            ItemFormat.Ascii => text,
            ItemFormat.Boolean => text.Trim() switch
            {
                "true" or "1" => true,
                "false" or "0" => false,
                _ => new TextValue(text),
            },
            _ => ValueInput.Number(text) ?? new TextValue(text),
        };

        return value is null || format.Holds(value);
    }
}
