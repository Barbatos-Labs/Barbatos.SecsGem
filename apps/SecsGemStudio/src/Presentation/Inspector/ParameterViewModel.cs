// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>What a field is about: its step, and the machine whose events and variables it can name.</summary>
internal sealed record ParameterContext(SimulationProject Project, Scenario Scenario, Node Node, EquipmentDefinition Machine);

/// <summary>Something that somebody can choose.</summary>
public sealed record Choice(ParameterValue Value, string Text)
{
    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>A field of a step.</summary>
public abstract partial class ParameterViewModel : ObservableObject
{
    private readonly IStudioTexts _texts;
    private readonly Action<string, ParameterValue?> _put;
    private bool _isShowing;

    private protected ParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        => (Definition, _texts, _put) = (definition, texts, put);

    /// <summary>Gets what kind of field it is.</summary>
    public ParameterDefinition Definition { get; }

    /// <summary>Gets what it is called.</summary>
    public string Name => _texts[TextExtensions.ParameterName(Definition.Name)];

    /// <summary>Gets what it takes.</summary>
    public string Hint => _texts.Expected(Definition);

    /// <summary>Gets what is wrong with it, or null.</summary>
    [ObservableProperty]
    public partial string? Problem { get; set; }

    /// <summary>Gets a value indicating whether the customer as whom the project is shown has something else in it than all.</summary>
    [ObservableProperty]
    public partial bool IsTheirs { get; internal set; }

    private protected IStudioTexts Texts => _texts;

    /// <summary>Makes what goes with a kind of field.</summary>
    internal static ParameterViewModel For(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put) => definition.Kind switch
    {
        ParameterKind.Flag => new FlagParameterViewModel(definition, texts, put),
        ParameterKind.Choice or ParameterKind.Scenario or ParameterKind.MessageTemplate or ParameterKind.ScenarioVariable => new ChoiceParameterViewModel(definition, texts, put),
        ParameterKind.Event or ParameterKind.Alarm or ParameterKind.Command => new SuggestParameterViewModel(definition, texts, put),
        ParameterKind.Events or ParameterKind.Variables or ParameterKind.Constants => new ChecklistParameterViewModel(definition, texts, put),
        ParameterKind.NamedValues => new PairsParameterViewModel(definition, texts, put),
        ParameterKind.Reports or ParameterKind.EventReports => new LinksParameterViewModel(definition, texts, put),
        ParameterKind.Sml => new SmlParameterViewModel(definition, texts, put),
        _ => new TextParameterViewModel(definition, texts, put),
    };

    /// <summary>Shows what the project has.</summary>
    internal void Show(ParameterContext context)
    {
        _isShowing = true;
        OnShow(context, context.Node[Definition.Name]);
        _isShowing = false;
    }

    private protected abstract void OnShow(ParameterContext context, ParameterValue? value);

    /// <summary>Puts what somebody chose into the project.</summary>
    private protected void Put(ParameterValue? value)
    {
        if (!_isShowing)
        {
            _put(Definition.Name, value);
        }
    }

    /// <summary>Says what the field takes, because what somebody typed is not that.</summary>
    private protected void Refuse() => Problem = Hint;

    /// <summary>Gives the events, variables or constants of the machine that a field can name.</summary>
    private protected static IEnumerable<(uint Id, string Name)> Known(ParameterKind kind, ParameterContext context) => kind switch
    {
        ParameterKind.Events or ParameterKind.Event or ParameterKind.EventReports => context.Machine.Events.Select(item => (item.Id, item.Name)),
        ParameterKind.Constants => context.Machine.Constants.Select(item => (item.Id, item.Name)),
        _ => context.Machine.Variables.Select(item => (item.Id, item.Name)),
    };
}

/// <summary>A field that is typed.</summary>
public partial class TextParameterViewModel : ParameterViewModel
{
    internal TextParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets or sets what it says.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>Gets what holds if it says nothing, or nothing.</summary>
    public string Placeholder => ValueInput.Write(Definition.Default);

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
        => Text = Definition.Kind == ParameterKind.Value && value is not null ? ValueInput.WriteSingle(value) : ValueInput.Write(value);

    partial void OnTextChanged(string value)
    {
        if (ValueInput.TryRead(Definition, value ?? string.Empty, out var read))
        {
            Put(read);
        }
        else
        {
            Refuse();
        }
    }
}

/// <summary>A field with a message in SML.</summary>
public sealed class SmlParameterViewModel : TextParameterViewModel
{
    internal SmlParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }
}

/// <summary>A field that is typed, with what the machine has to choose from.</summary>
public sealed partial class SuggestParameterViewModel : TextParameterViewModel
{
    internal SuggestParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets what there is.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Choice> Options { get; private set; } = [];

    /// <summary>Gets or sets the one that was chosen, or null if it is something else.</summary>
    [ObservableProperty]
    public partial Choice? Selected { get; set; }

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
    {
        List<Choice> options = Definition.Kind switch
        {
            ParameterKind.Alarm => [.. context.Machine.Alarms.Select(item => new Choice(item.Id, $"{item.Id} {item.Text}"))],
            ParameterKind.Command => [.. context.Machine.Commands.Select(item => new Choice(item.Name, item.Name))],
            _ => [.. Known(Definition.Kind, context).Select(item => new Choice(item.Id, $"{item.Id} {item.Name}"))],
        };

        if (!options.SequenceEqual(Options))
        {
            Options = options;
        }

        Selected = Options.FirstOrDefault(option => option.Value == value);
        Text = Selected?.Text ?? ValueInput.Write(value);
    }

    partial void OnSelectedChanged(Choice? value)
    {
        if (value is not null)
        {
            Put(value.Value);
        }
    }
}

/// <summary>A field that is on or off.</summary>
public sealed partial class FlagParameterViewModel : ParameterViewModel
{
    internal FlagParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets or sets a value indicating whether it is on.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    private protected override void OnShow(ParameterContext context, ParameterValue? value) => IsOn = (value ?? Definition.Default) is FlagValue { Flag: true };

    partial void OnIsOnChanged(bool value) => Put(value);
}

/// <summary>A field that holds one of a few.</summary>
public sealed partial class ChoiceParameterViewModel : ParameterViewModel
{
    internal ChoiceParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets what there is.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Choice> Options { get; private set; } = [];

    /// <summary>Gets or sets the one that was chosen, or null.</summary>
    [ObservableProperty]
    public partial Choice? Selected { get; set; }

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
    {
        List<Choice> options = Definition.Kind switch
        {
            ParameterKind.Scenario => [.. context.Project.Scenarios.Where(scenario => scenario.Id != context.Scenario.Id).Select(scenario => new Choice(scenario.Id.Value, scenario.Name))],
            ParameterKind.MessageTemplate => [.. context.Project.Messages.Select(message => new Choice(message.Id.Value, message.Id.Value))],
            ParameterKind.ScenarioVariable => [.. context.Scenario.Variables.Select(variable => new Choice(variable.Name, variable.Name))],
            _ => [.. Definition.Choices.Select(choice => new Choice(choice, Texts.Find($"choice.{choice}") ?? choice))],
        };

        // What the project has and what there is no longer are not the same. It is shown until somebody changes it.
        if (value is not null && !options.Exists(option => option.Value == value))
        {
            options.Add(new Choice(value, ValueInput.Write(value)));
        }

        if (!options.SequenceEqual(Options))
        {
            Options = options;
        }

        Selected = Options.FirstOrDefault(option => option.Value == (value ?? Definition.Default));
    }

    partial void OnSelectedChanged(Choice? value)
    {
        if (value is not null)
        {
            Put(value.Value);
        }
    }
}

/// <summary>One line of a list that can be ticked.</summary>
public sealed partial class CheckItem(uint id, string name, bool isChecked, Action changed) : ObservableObject
{
    private bool _isChecked = isChecked;

    /// <summary>Gets its number.</summary>
    public uint Id => id;

    /// <summary>Gets its number and its name.</summary>
    public string Text => name.Length == 0 ? $"{id}" : $"{id} {name}";

    /// <summary>Gets or sets a value indicating whether it is ticked.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (SetProperty(ref _isChecked, value))
            {
                changed();
            }
        }
    }

    /// <summary>Makes the lines for what there is and what is ticked already, known or not.</summary>
    internal static List<CheckItem> For(IEnumerable<(uint Id, string Name)> known, IReadOnlyCollection<uint> ticked, Action changed)
    {
        var there = known.DistinctBy(item => item.Id).ToList();
        var unknown = ticked.Where(id => there.TrueForAll(item => item.Id != id)).Distinct().Select(id => (id, string.Empty));
        return [.. there.Concat(unknown).Select(item => new CheckItem(item.Item1, item.Item2, ticked.Contains(item.Item1), changed))];
    }

    /// <summary>Gives what is ticked now: what was before in its order, then what is new.</summary>
    internal static ListValue Ticked(IEnumerable<CheckItem> items, IReadOnlyCollection<uint> before)
    {
        var now = items.Where(item => item.IsChecked).Select(item => item.Id).ToList();
        return new ListValue([.. before.Where(now.Contains).Concat(now.Where(id => !before.Contains(id))).Select(id => new NumberValue(id))]);
    }
}

/// <summary>A field that holds some of what the machine has.</summary>
public sealed partial class ChecklistParameterViewModel : ParameterViewModel
{
    private uint[] _ticked = [];

    internal ChecklistParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets what there is.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CheckItem> Items { get; private set; } = [];

    /// <summary>Gets a value indicating whether nothing is ticked and that means all of them.</summary>
    [ObservableProperty]
    public partial bool IsAll { get; private set; }

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
    {
        _ticked = [.. ParameterRules.Numbers(value)];
        IsAll = _ticked.Length == 0 && !Definition.IsRequired;
        var items = CheckItem.For(Known(Definition.Kind, context), _ticked, OnTicked);

        if (!items.Select(item => (item.Text, item.IsChecked)).SequenceEqual(Items.Select(item => (item.Text, item.IsChecked))))
        {
            Items = items;
        }
    }

    private void OnTicked()
    {
        var ticked = CheckItem.Ticked(Items, _ticked);
        Put(ticked.Items.Count == 0 ? null : ticked);
    }
}

/// <summary>A row with a name and a value.</summary>
public sealed partial class PairRow(string name, string value, Action changed) : ObservableObject
{
    private string _name = name;
    private string _value = value;

    /// <summary>Gets or sets the name.</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value ?? string.Empty))
            {
                changed();
            }
        }
    }

    /// <summary>Gets or sets the value.</summary>
    public string Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value ?? string.Empty))
            {
                changed();
            }
        }
    }
}

/// <summary>A field with rows of a name and a value.</summary>
public sealed partial class PairsParameterViewModel : ParameterViewModel
{
    internal PairsParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
    {
    }

    /// <summary>Gets the rows.</summary>
    public ObservableCollection<PairRow> Rows { get; } = [];

    /// <summary>Gets the names there are.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Names { get; private set; } = [];

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
    {
        var names = (context.Node["command"] is TextValue command
            ? context.Machine.Commands.Find(item => item.Name == command.Text)?.Parameters.Select(parameter => parameter.Name)
            : context.Machine.Variables.Where(variable => variable.Kind == VariableKind.Data).Select(variable => variable.Name))?.ToList() ?? [];

        if (!names.SequenceEqual(Names))
        {
            Names = names;
        }

        // Rows that say the same stay, and with them the place where somebody is typing.
        if ((Read() ?? new ListValue([])) != (value ?? new ListValue([])))
        {
            Rows.Clear();

            foreach (var pair in ParameterRules.Groups(value))
            {
                Rows.Add(new PairRow(ValueInput.Write(pair["name"]), ValueInput.WriteSingle(pair["value"]), OnRowChanged));
            }
        }
    }

    [RelayCommand]
    private void Add()
    {
        Rows.Add(new PairRow(Names.FirstOrDefault(name => Rows.All(row => row.Name != name)) ?? string.Empty, string.Empty, OnRowChanged));
        OnRowChanged();
    }

    [RelayCommand]
    private void Remove(PairRow row)
    {
        Rows.Remove(row);
        OnRowChanged();
    }

    private void OnRowChanged()
    {
        if (Read() is { } value)
        {
            Put(value.Items.Count == 0 ? null : value);
        }
        else
        {
            Refuse();
        }
    }

    /// <summary>Reads the rows, or gives null if one is not complete.</summary>
    private ListValue? Read() => Rows.All(row => row.Name.Length > 0)
        ? new ListValue([.. Rows.Select(row => new GroupValue([new Field("name", row.Name), new Field("value", ValueInput.Single(row.Value))]))])
        : null;
}

/// <summary>A row with a number, and what goes with it.</summary>
public sealed partial class LinkRow : ObservableObject
{
    private readonly Action _changed;
    private string _number;

    internal LinkRow(uint? id, IReadOnlyList<uint> ticked, IEnumerable<(uint Id, string Name)> known, Action changed)
    {
        (_changed, _number, Before) = (changed, $"{id}", ticked);
        Items = CheckItem.For(known, ticked, changed);
    }

    /// <summary>Gets or sets the number: a report, or an event.</summary>
    public string Number
    {
        get => _number;
        set
        {
            if (SetProperty(ref _number, value ?? string.Empty))
            {
                _changed();
            }
        }
    }

    /// <summary>Gets what can go with it.</summary>
    public IReadOnlyList<CheckItem> Items { get; }

    internal IReadOnlyList<uint> Before { get; }

    internal uint? Id => uint.TryParse(_number.Trim().Split(' ')[0], out var id) ? id : null;
}

/// <summary>A field that says which variables are in a report, or which reports come with an event.</summary>
public sealed partial class LinksParameterViewModel : ParameterViewModel
{
    private readonly (string First, string Second) _names;
    private List<(uint Id, string Name)> _known = [];

    internal LinksParameterViewModel(ParameterDefinition definition, IStudioTexts texts, Action<string, ParameterValue?> put)
        : base(definition, texts, put)
        => _names = definition.Kind == ParameterKind.Reports ? ("id", "variables") : ("event", "reports");

    /// <summary>Gets the rows.</summary>
    public ObservableCollection<LinkRow> Rows { get; } = [];

    /// <summary>Gets the numbers to choose from, or none if any will do.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Numbers { get; private set; } = [];

    /// <summary>Gets a value indicating whether the rows are reports, and not events.</summary>
    public bool IsReports => Definition.Kind == ParameterKind.Reports;

    /// <summary>Gets what the number is.</summary>
    public string NumberName => Texts[IsReports ? "inspector.report" : "inspector.event"];

    private protected override void OnShow(ParameterContext context, ParameterValue? value)
    {
        List<(uint Id, string Name)> known = IsReports ? [.. Known(Definition.Kind, context)] : [.. ReportsIn(context)];
        var isAnother = !known.SequenceEqual(_known);
        _known = known;

        List<string> numbers = IsReports ? [] : [.. Known(Definition.Kind, context).Select(item => $"{item.Id} {item.Name}")];

        if (!numbers.SequenceEqual(Numbers))
        {
            Numbers = numbers;
        }

        if (isAnother || (Read() ?? new ListValue([])) != (value ?? new ListValue([])))
        {
            Rows.Clear();

            foreach (var group in ParameterRules.Groups(value))
            {
                var id = group[_names.First] is NumberValue number ? (uint)number.Number : (uint?)null;
                Rows.Add(new LinkRow(id, [.. ParameterRules.Numbers(group[_names.Second])], known, OnRowChanged) { Number = Shown(id) });
            }
        }
    }

    /// <summary>Finds the reports that the scenario defines, and those that the machine comes with.</summary>
    private static IEnumerable<(uint Id, string Name)> ReportsIn(ParameterContext context) => context.Scenario.Nodes
        .Where(node => node.Type == "host.define-reports")
        .SelectMany(node => ParameterRules.Groups(node["reports"]))
        .Select(report => report["id"])
        .OfType<NumberValue>()
        .Select(id => (uint)id.Number)
        .Concat(context.Machine.Reports.Select(report => report.Id))
        .Distinct()
        .Order()
        .Select(id => (id, string.Empty));

    [RelayCommand]
    private void Add()
    {
        var used = Rows.Select(row => row.Id).ToHashSet();
        var next = IsReports ? Enumerable.Range(1, int.MaxValue).Select(id => (uint?)id).First(id => !used.Contains(id)) : null;
        Rows.Add(new LinkRow(next, [], _known, OnRowChanged));
        OnRowChanged();
    }

    [RelayCommand]
    private void Remove(LinkRow row)
    {
        Rows.Remove(row);
        OnRowChanged();
    }

    private void OnRowChanged()
    {
        if (Read() is { } value)
        {
            Put(value.Items.Count == 0 ? null : value);
        }
        else
        {
            Refuse();
        }
    }

    private string Shown(uint? id) => Numbers.FirstOrDefault(number => number.StartsWith($"{id} ", StringComparison.Ordinal)) ?? $"{id}";

    private ListValue? Read() => Rows.All(row => row.Id is not null)
        ? new ListValue([.. Rows.Select(row => new GroupValue(
            [new Field(_names.First, new NumberValue(row.Id!.Value)), new Field(_names.Second, CheckItem.Ticked(row.Items, row.Before))]))])
        : null;
}
