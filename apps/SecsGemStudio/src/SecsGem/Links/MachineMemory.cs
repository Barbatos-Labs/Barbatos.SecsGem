// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.SecsGem.Messages;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>What the variables and constants of a machine are during a run, and the machine made of them.</summary>
internal sealed class MachineMemory
{
    private readonly EquipmentDefinition _definition;
    private readonly ConcurrentDictionary<uint, ParameterValue> _variables;
    private readonly ConcurrentDictionary<uint, ParameterValue> _constants;

    public MachineMemory(EquipmentDefinition definition)
    {
        _definition = definition;
        _variables = new(definition.Variables.Where(variable => variable.Value is not null).DistinctBy(variable => variable.Id).ToDictionary(variable => variable.Id, variable => variable.Value!));
        _constants = new(definition.Constants.DistinctBy(constant => constant.Id).ToDictionary(constant => constant.Id, constant => constant.Value));
    }

    /// <summary>Keeps the value of a status variable from now on.</summary>
    public void Set(uint variable, ParameterValue value) => _variables[variable] = value;

    /// <summary>Tells the library what the machine has.</summary>
    /// <param name="model">Where to.</param>
    /// <param name="onCommand">What happens when the host sends a command, and what HCACK it gets.</param>
    public void Describe(GemEquipmentModelBuilder model, Func<string, byte> onCommand)
    {
        foreach (var variable in _definition.Variables)
        {
            if (variable.Kind == VariableKind.Status)
            {
                model.AddStatusVariable(variable.Id, variable.Name, () => Read(_variables, variable.Id, variable.Format), variable.Units);
            }
            else if (variable.Value is not null)
            {
                model.AddDataVariable(variable.Id, variable.Name, () => Read(_variables, variable.Id, variable.Format), variable.Units);
            }
            else
            {
                model.AddDataVariable(variable.Id, variable.Name, variable.Units);
            }
        }

        foreach (var constant in _definition.Constants)
        {
            model.AddConstant(new GemEquipmentConstant
            {
                Id = constant.Id,
                Name = constant.Name,
                Units = constant.Units,
                Read = () => Read(_constants, constant.Id, constant.Format),
                Write = constant.IsReadOnly ? null : item => Write(constant, item),
                Minimum = Bound(constant, constant.Minimum),
                Maximum = Bound(constant, constant.Maximum),
                Default = Bound(constant, constant.Value),
            });
        }

        foreach (var @event in _definition.Events)
        {
            model.AddEvent(@event.Id, @event.Name, [.. @event.Variables], @event.IsEnabledByDefault);
        }

        foreach (var report in _definition.Reports)
        {
            model.AddReport(report.Id, [.. report.Variables]);
        }

        foreach (var alarm in _definition.Alarms)
        {
            model.AddAlarm(new GemAlarm
            {
                Id = alarm.Id,
                Text = alarm.Text,
                SetEventId = alarm.SetEvent ?? 0,
                ClearEventId = alarm.ClearEvent ?? 0,
                EnabledByDefault = alarm.IsEnabledByDefault,
            });
        }

        foreach (var command in _definition.Commands)
        {
            model.AddRemoteCommand(
                command.Name,
                (_, _) => ValueTask.FromResult((GemHostCommandAcknowledgement)onCommand(command.Name)),
                command.RequiresRemoteControl);
        }
    }

    private static SecsItem Read(ConcurrentDictionary<uint, ParameterValue> values, uint id, ItemFormat format)
        => (values.TryGetValue(id, out var value) ? Items.Make(format, value) : null) ?? Items.Empty(format);

    private static Func<SecsItem>? Bound(ConstantDefinition constant, decimal? number)
        => number is { } bound ? Bound(constant, new NumberValue(bound)) : null;

    private static Func<SecsItem>? Bound(ConstantDefinition constant, ParameterValue value)
    {
        using var probe = Items.Make(constant.Format, value);
        return probe is null ? null : () => Items.Make(constant.Format, value)!;
    }

    /// <summary>Takes what a host writes, in whatever format it chose. The library has looked at the limits.</summary>
    private bool Write(ConstantDefinition constant, SecsItem item)
    {
        if (Items.ToValue(item) is not { } value || Items.Make(constant.Format, value) is not { } fitting)
        {
            return false;
        }

        fitting.Dispose();
        _constants[constant.Id] = value;
        return true;
    }
}
