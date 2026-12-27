// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Machines;

/// <summary>What the machine that was selected last has: its variables, events, alarms and commands.</summary>
public sealed partial class MachineViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly DefinitionTable<VariableDefinition> _variables;
    private readonly DefinitionTable<ConstantDefinition> _constants;
    private readonly DefinitionTable<EventDefinition> _events;
    private readonly DefinitionTable<ReportDefinition> _reports;
    private readonly DefinitionTable<AlarmDefinition> _alarms;
    private readonly DefinitionTable<CommandDefinition> _commands;
    private Id<Endpoint>? _machine;

    /// <summary>Makes it.</summary>
    public MachineViewModel(ProjectDesk desk, ISelection selection)
    {
        (_desk, _selection) = (desk, selection);

        _variables = new((item, all) => new VariableRow(item ?? new() { Id = Next(all.Select(other => other.Id), 1000), Name = "Variable", Format = ItemFormat.Ascii }), items => Put(definition => definition with { Variables = items }));
        _constants = new((item, all) => new ConstantRow(item ?? new() { Id = Next(all.Select(other => other.Id), 3000), Name = "Constant", Format = ItemFormat.U4, Value = 0 }), items => Put(definition => definition with { Constants = items }));
        _events = new((item, all) => new EventRow(item ?? new() { Id = Next(all.Select(other => other.Id), 100), Name = "Event" }), items => Put(definition => definition with { Events = items }));
        _reports = new((item, all) => new ReportRow(item ?? new() { Id = Next(all.Select(other => other.Id), 0) }), items => Put(definition => definition with { Reports = items }));
        _alarms = new((item, all) => new AlarmRow(item ?? new() { Id = Next(all.Select(other => (uint)other.Id), 0), Text = "Alarm" }), items => Put(definition => definition with { Alarms = items }));
        _commands = new((item, all) => new CommandRow(item ?? new() { Name = $"COMMAND{all.Count + 1}" }), items => Put(definition => definition with { Commands = items }));

        _desk.Changed += OnChanged;
        _selection.Changed += OnChanged;
        Refresh();
    }

    /// <summary>Gets the formats that a value can have.</summary>
    public static IReadOnlyList<ItemFormat> Formats { get; } = Enum.GetValues<ItemFormat>();

    /// <summary>Gets the name of the machine, or null if there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMachine))]
    public partial string? Name { get; private set; }

    /// <summary>Gets a value indicating whether there is a machine.</summary>
    public bool HasMachine => Name is not null;

    /// <summary>Gets its variables.</summary>
    public DefinitionTable Variables => _variables;

    /// <summary>Gets its constants.</summary>
    public DefinitionTable Constants => _constants;

    /// <summary>Gets its events.</summary>
    public DefinitionTable Events => _events;

    /// <summary>Gets the reports that it comes with.</summary>
    public DefinitionTable Reports => _reports;

    /// <summary>Gets its alarms.</summary>
    public DefinitionTable Alarms => _alarms;

    /// <summary>Gets its commands.</summary>
    public DefinitionTable Commands => _commands;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnChanged;
        _selection.Changed -= OnChanged;
    }

    /// <summary>Gives the number after the highest that is taken.</summary>
    private static uint Next(IEnumerable<uint> taken, uint before) => taken.Append(before).Max() + 1;

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        if (_selection.Current is SelectedEndpoint { Endpoint: var chosen } && _desk.Project?.FindEndpoint(chosen) is { Role: EndpointRole.Equipment })
        {
            _machine = chosen;
        }

        var machine = _machine is { } id ? _desk.Project?.FindEndpoint(id) : null;

        // With nothing chosen it is the first, so that the page is never empty while there is a machine.
        machine ??= _desk.Project?.Endpoints.Find(endpoint => endpoint.Role == EndpointRole.Equipment);
        _machine = machine?.Id;

        var definition = machine?.Definition ?? EquipmentDefinition.Empty;
        _variables.Show(definition.Variables);
        _constants.Show(definition.Constants);
        _events.Show(definition.Events);
        _reports.Show(definition.Reports);
        _alarms.Show(definition.Alarms);
        _commands.Show(definition.Commands);
        Name = machine?.Name;
    }

    private void Put(Func<EquipmentDefinition, EquipmentDefinition> change)
    {
        if (_machine is { } id && _desk.Project?.FindEndpoint(id) is { } machine)
        {
            _desk.Apply("edit.machine-data", new ChangeEndpoint(machine with { Definition = change(machine.Definition) }));
        }
    }
}
