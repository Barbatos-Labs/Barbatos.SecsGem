// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Machines;

/// <summary>What the machine that was selected last has: its variables, events, alarms and commands.</summary>
public sealed partial class MachineViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly DefinitionTable<VariableDefinition> _variables;
    private readonly DefinitionTable<ConstantDefinition> _constants;
    private readonly DefinitionTable<EventDefinition> _events;
    private readonly DefinitionTable<ReportDefinition> _reports;
    private readonly DefinitionTable<AlarmDefinition> _alarms;
    private readonly DefinitionTable<CommandDefinition> _commands;
    private Id<Endpoint>? _machine;

    /// <summary>Makes it.</summary>
    public MachineViewModel(ProjectDesk desk, ISelection selection, IStudioTexts texts)
    {
        (_desk, _selection, _texts) = (desk, selection, texts);

        _variables = new(
            (item, all) => new VariableRow(item ?? new() { Id = Next(all.Select(other => other.Id), 1000), Name = "Variable", Format = ItemFormat.Ascii }),
            items => Put(definition => definition with { Variables = items }),
            item => Part($"VID {item.Id} {item.Name}", MachinePart.Variable, item.Id),
            Nothing,
            (item, other) => item with { Id = other.Id });
        _constants = new(
            (item, all) => new ConstantRow(item ?? new() { Id = Next(all.Select(other => other.Id), 3000), Name = "Constant", Format = ItemFormat.U4, Value = 0 }),
            items => Put(definition => definition with { Constants = items }),
            item => Part($"ECID {item.Id} {item.Name}", MachinePart.Constant, item.Id),
            Nothing,
            (item, other) => item with { Id = other.Id });
        _events = new(
            (item, all) => new EventRow(item ?? new() { Id = Next(all.Select(other => other.Id), 100), Name = "Event" }),
            items => Put(definition => definition with { Events = items }),
            item => Part($"CEID {item.Id} {item.Name}", MachinePart.Event, item.Id),
            OnEvents,
            (item, other) => item with { Id = other.Id });
        _reports = new(
            (item, all) => new ReportRow(item ?? new() { Id = Next(all.Select(other => other.Id), 0) }),
            items => Put(definition => definition with { Reports = items }),
            item => Part($"RPTID {item.Id}", MachinePart.Report, item.Id),
            OnReports,
            (item, other) => item with { Id = other.Id });
        _alarms = new(
            (item, all) => new AlarmRow(item ?? new() { Id = Next(all.Select(other => (uint)other.Id), 0), Text = "Alarm" }),
            items => Put(definition => definition with { Alarms = items }),
            item => Part($"ALID {item.Id} {item.Text}", MachinePart.Alarm, (decimal)item.Id),
            OnAlarms,
            (item, other) => item with { Id = other.Id });
        _commands = new(
            (item, all) => new CommandRow(item ?? new() { Name = $"COMMAND{all.Count + 1}" }),
            items => Put(definition => definition with { Commands = items }),
            item => Part($"RCMD {item.Name}", MachinePart.Command, item.Name),
            Nothing,
            (item, other) => item with { Name = other.Name });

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

    /// <summary>Gets or sets which of the tables is in front, in their order.</summary>
    [ObservableProperty]
    public partial int Page { get; set; }

    // In the order of the kinds of parts, and of the pages.
    private DefinitionTable[] Tables => [_variables, _constants, _events, _reports, _alarms, _commands];

    /// <summary>Finds the table that a row is in.</summary>
    public DefinitionTable? TableOf(DefinitionRow row) => Tables.FirstOrDefault(table => table.Rows.Contains(row));

    /// <summary>Selects something that the machine has, and brings its table to the front.</summary>
    /// <param name="part">What it is.</param>
    /// <param name="id">The number of it, or the name of a command.</param>
    public void Show(MachinePart part, ParameterValue id)
    {
        Page = (int)part;
        Tables[Page].Selected = Tables[Page].Rows.FirstOrDefault(row => row.Dragged is DraggedPart dragged && dragged.Id == id);
    }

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
        var before = _machine;

        if (_selection.Current is SelectedEndpoint { Endpoint: var chosen } && _desk.Project?.FindEndpoint(chosen) is { Role: EndpointRole.Equipment })
        {
            _machine = chosen;
        }

        var machine = _machine is { } id ? _desk.Project?.FindEndpoint(id) : null;

        // With nothing chosen it is the first, so that the page is never empty while there is a machine.
        machine ??= _desk.Project?.Endpoints.Find(endpoint => endpoint.Role == EndpointRole.Equipment);
        _machine = machine?.Id;

        var (definition, isAnother) = (machine?.Definition ?? EquipmentDefinition.Empty, _machine != before);
        _variables.Show(definition.Variables, isAnother);
        _constants.Show(definition.Constants, isAnother);
        _events.Show(definition.Events, isAnother);
        _reports.Show(definition.Reports, isAnother);
        _alarms.Show(definition.Alarms, isAnother);
        _commands.Show(definition.Commands, isAnother);
        Name = machine?.Name;
    }

    private DraggedPart? Part(string title, MachinePart part, ParameterValue id) => _machine is { } machine ? new DraggedPart(title, machine, part, id) : null;

    private DropAim Nothing(Dragged what, DefinitionRow? row) => new(_texts["drop.nothing"], []);

    /// <summary>An event has values that mean something only when it happens.</summary>
    private DropAim OnEvents(Dragged what, DefinitionRow? row)
        => row is EventRow events && IsOwn(what, MachinePart.Variable, out var variable)
            ? Longer(what, variable, $"CEID {events.Id} {events.Name}", events.Variables, longer => events.Variables = longer)
            : Nothing(what, row);

    /// <summary>A report is a list of variables, and a new one can begin with any of them.</summary>
    private DropAim OnReports(Dragged what, DefinitionRow? row)
    {
        if (!IsOwn(what, MachinePart.Variable, out var variable))
        {
            return Nothing(what, row);
        }

        if (row is ReportRow report)
        {
            return Longer(what, variable, $"RPTID {report.Id}", report.Variables, longer => report.Variables = longer);
        }

        var text = _texts.Fill("drop.new-report", ("what", what.Title));
        return new DropAim(text, [new MenuEntry(text, () => _reports.Add(empty => empty with { Variables = [variable] }))]);
    }

    /// <summary>An alarm can say with an event that it is set, and with another one that it is over.</summary>
    private DropAim OnAlarms(Dragged what, DefinitionRow? row)
        => row is AlarmRow alarm && IsOwn(what, MachinePart.Event, out var id)
            ? new DropAim(_texts.Fill("drop.alarm", ("what", what.Title), ("to", $"ALID {alarm.Id} {alarm.Text}")),
            [
                new MenuEntry(_texts["drop.alarm-set"], () => alarm.SetEvent = $"{id}"),
                new MenuEntry(_texts["drop.alarm-cleared"], () => alarm.ClearEvent = $"{id}"),
            ])
            : Nothing(what, row);

    /// <summary>What another machine has means nothing here, even if the number is the same.</summary>
    private bool IsOwn(Dragged what, MachinePart part, out uint id)
    {
        var own = what is DraggedPart dragged && dragged.Part == part && dragged.Machine == _machine ? dragged.Id as NumberValue : null;
        id = (uint)(own?.Number ?? 0);
        return own is not null;
    }

    /// <summary>Puts a number behind those that a row has.</summary>
    private DropAim Longer(Dragged what, uint id, string to, string numbers, Action<string> put)
    {
        if (numbers.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Contains($"{id}"))
        {
            return new DropAim(_texts.Fill("drop.there", ("what", what.Title), ("to", to)), []);
        }

        var text = _texts.Fill("drop.longer", ("what", what.Title), ("to", to));
        return new DropAim(text, [new MenuEntry(text, () => put(string.IsNullOrWhiteSpace(numbers) ? $"{id}" : $"{numbers.Trim()}, {id}"))]);
    }

    private void Put(Func<EquipmentDefinition, EquipmentDefinition> change)
    {
        if (_machine is { } id && _desk.Project?.FindEndpoint(id) is { } machine)
        {
            _desk.Apply("edit.machine-data", new ChangeEndpoint(machine with { Definition = change(machine.Definition) }));
        }
    }
}
