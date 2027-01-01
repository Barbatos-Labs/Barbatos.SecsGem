// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Production;

/// <summary>A scenario that a step of a route can have, or none.</summary>
/// <param name="Id">The scenario, or null for none.</param>
/// <param name="Name">What the list calls it.</param>
public sealed record ScenarioChoice(Id<Scenario>? Id, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>A machine that can do a step of a route, or that could.</summary>
public sealed partial class MachineChoice : ObservableObject
{
    private readonly Action<Id<Endpoint>, bool> _set;

    internal MachineChoice(Id<Endpoint> id, string name, bool isTaken, Action<Id<Endpoint>, bool> set)
    {
        (Id, Name, IsTaken) = (id, name, isTaken);
        _set = set;
    }

    /// <summary>Gets which one it is.</summary>
    public Id<Endpoint> Id { get; }

    /// <summary>Gets what it is called.</summary>
    public string Name { get; }

    /// <summary>Gets or sets a value indicating whether it can do the step.</summary>
    [ObservableProperty]
    public partial bool IsTaken { get; set; }

    partial void OnIsTakenChanged(bool value) => _set?.Invoke(Id, value);
}

/// <summary>Reads the numbers of products and plans, each between what the project takes.</summary>
internal static class ProductionNumbers
{
    public static bool TryRead(string name, string text, out decimal value)
    {
        value = ValueInput.TryNumber(text, out var number) ? number.Value : 0;
        var (least, most) = ProductionRange.All[name];
        return number is not null && value >= least && value <= most;
    }

    public static bool TryRead(string name, string text, out int value)
    {
        var isThere = TryRead(name, text, out decimal number) && number == decimal.Truncate(number);
        value = isThere ? (int)number : 0;
        return isThere;
    }

    public static string Write(decimal number) => ValueInput.Write(number);
}

/// <summary>Something that goes into the units at a step.</summary>
public sealed partial class MaterialRow : DefinitionRow<Material>
{
    internal MaterialRow(Material model) => (Name, Code, Lasts) = (model.Name, model.Code, $"{model.Lasts}");

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets how its lots are numbered.</summary>
    [ObservableProperty]
    public partial string Code { get; set; }

    /// <summary>Gets or sets for how many units one is enough.</summary>
    [ObservableProperty]
    public partial string Lasts { get; set; }

    internal override Material? Read()
        => Name.Trim().Length > 0 && CodePattern.IsValid(Code.Trim()) && ProductionNumbers.TryRead("lasts", Lasts, out int lasts) ? new Material(Name.Trim(), Code.Trim(), lasts) : null;
}

/// <summary>A step of a route.</summary>
public sealed partial class OperationRow : DefinitionRow<Operation>
{
    private readonly DefinitionTable<Material> _materials;
    private ValueList<Material> _has;
    private ValueList<Id<Endpoint>> _machines;
    private (Id<Scenario>? Before, Id<Scenario>? With) _scenarios;
    private SimulationProject _project = null!;
    private IStudioTexts _texts = null!;

    internal OperationRow(Operation model, SimulationProject project, IStudioTexts texts)
    {
        (Name, Recipe) = (model.Name, model.Recipe);
        (Seconds, Spread, FailRate) = (ProductionNumbers.Write(model.Seconds), ProductionNumbers.Write(model.Spread), ProductionNumbers.Write(model.FailRate));
        (_machines, _scenarios, _has) = (model.Machines, (model.Preparation, model.Scenario), model.Materials);
        _materials = new(
            (item, all) => new MaterialRow(item ?? new Material(texts.Fill("production.new-material", ("number", $"{all.Count + 1}")), "M{number:000}", 1000)),
            items =>
            {
                _has = items;
                OnPropertyChanged(nameof(Materials));
            },
            _ => null,
            (_, _) => new Dragging.DropAim(texts["drop.nothing"], []),
            (item, other) => item with { Name = other.Name });
        _materials.Show(_has);
        Look(project, texts);
    }

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets what the machine is told to do with the lot.</summary>
    [ObservableProperty]
    public partial string Recipe { get; set; }

    /// <summary>Gets or sets how many seconds it takes for a lot.</summary>
    [ObservableProperty]
    public partial string Seconds { get; set; }

    /// <summary>Gets or sets how many seconds it can take less, or more.</summary>
    [ObservableProperty]
    public partial string Spread { get; set; }

    /// <summary>Gets or sets how many of a hundred units come out bad.</summary>
    [ObservableProperty]
    public partial string FailRate { get; set; }

    /// <summary>Gets what stands over the table of what goes into the units here.</summary>
    [ObservableProperty]
    public partial string MaterialsTitle { get; private set; } = string.Empty;

    /// <summary>Gets what goes into the units here.</summary>
    public DefinitionTable Materials => _materials;

    /// <summary>Gets the machines that there are, and which of them can do it.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MachineChoice> Machines { get; private set; } = [];

    /// <summary>Gets the names of those that can.</summary>
    [ObservableProperty]
    public partial string MachineNames { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether none of them can.</summary>
    public bool HasNoMachine => _machines.Count == 0;

    /// <summary>Gets the scenarios to choose from.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ScenarioChoice> Scenarios { get; private set; } = [];

    /// <summary>Gets or sets the scenario that a machine goes through with each lot.</summary>
    public ScenarioChoice? Scenario
    {
        get => ChoiceOf(_scenarios.With);

        // A list that is filled again says that nothing is chosen for a moment. Nobody has said that.
        set
        {
            if (value is not null && value.Id != _scenarios.With)
            {
                _scenarios.With = value.Id;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Gets or sets the scenario that each machine goes through once, before its first lot.</summary>
    public ScenarioChoice? Preparation
    {
        get => ChoiceOf(_scenarios.Before);
        set
        {
            if (value is not null && value.Id != _scenarios.Before)
            {
                _scenarios.Before = value.Id;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Lets one more machine do it, or one less.</summary>
    internal void Set(Id<Endpoint> machine, bool isTaken)
    {
        if (_machines.Contains(machine) != isTaken)
        {
            _machines = isTaken ? _machines.Add(machine) : _machines.RemoveAll(other => other == machine);
            Look(_project, _texts);
            OnPropertyChanged(nameof(HasNoMachine));
        }
    }

    /// <summary>Has it run a scenario.</summary>
    internal void Run(Id<Scenario> scenario, bool isBefore)
    {
        var choice = new ScenarioChoice(scenario, string.Empty);

        if (isBefore)
        {
            Preparation = choice;
        }
        else
        {
            Scenario = choice;
        }
    }

    /// <summary>Asks whether a machine can do it.</summary>
    internal bool Has(Id<Endpoint> machine) => _machines.Contains(machine);

    /// <summary>Takes over what the machines and the scenarios of the project are called.</summary>
    internal void Look(SimulationProject project, IStudioTexts texts)
    {
        (_project, _texts) = (project, texts);
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Select(machine => (machine.Id, machine.Name, IsTaken: _machines.Contains(machine.Id))).ToList();

        if (!machines.SequenceEqual(Machines.Select(machine => (machine.Id, machine.Name, machine.IsTaken))))
        {
            Machines = [.. machines.Select(machine => new MachineChoice(machine.Id, machine.Name, machine.IsTaken, Set))];
        }

        MaterialsTitle = texts.Fill("production.materials", ("step", Name));

        // In the order in which somebody has chosen them: a lot goes to the first that has time.
        MachineNames = string.Join(", ", _machines.Select(machine => project.FindEndpoint(machine)?.Name ?? machine.Value));
        ScenarioChoice[] scenarios = [new(null, texts["production.no-scenario"]), .. project.Scenarios.Select(scenario => new ScenarioChoice(scenario.Id, scenario.Name))];

        if (!scenarios.SequenceEqual(Scenarios))
        {
            Scenarios = scenarios;
            OnPropertyChanged(nameof(Scenario));
            OnPropertyChanged(nameof(Preparation));
        }
    }

    internal override Operation? Read()
        => Name.Trim().Length > 0
            && ProductionNumbers.TryRead("seconds", Seconds, out decimal seconds)
            && ProductionNumbers.TryRead("spread", Spread, out decimal spread)
            && ProductionNumbers.TryRead("failRate", FailRate, out decimal failRate)
            ? new Operation
            {
                Name = Name.Trim(),
                Machines = _machines,
                Preparation = _scenarios.Before,
                Scenario = _scenarios.With,
                Recipe = Recipe.Trim(),
                Seconds = seconds,
                Spread = spread,
                FailRate = failRate,
                Materials = _has,
            }
            : null;

    private ScenarioChoice? ChoiceOf(Id<Scenario>? scenario) => Scenarios.FirstOrDefault(choice => choice.Id == scenario) ?? (scenario is { } gone ? new ScenarioChoice(gone, gone.Value) : null);
}

/// <summary>What there is to set of a product besides its route.</summary>
public sealed partial class ProductRow : DefinitionRow<Product>
{
    private readonly Id<Product> _id;

    internal ProductRow(Product model)
    {
        _id = model.Id;
        (Name, LotCode, UnitCode, LotSize, Share) = (model.Name, model.LotCode, model.UnitCode, $"{model.LotSize}", $"{model.Share}");
        Route = model.Route;
    }

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Gets or sets how its lots are numbered.</summary>
    [ObservableProperty]
    public partial string LotCode { get; set; }

    /// <summary>Gets or sets how many units there are in a lot.</summary>
    [ObservableProperty]
    public partial string LotSize { get; set; }

    /// <summary>Gets or sets what is written on each unit.</summary>
    [ObservableProperty]
    public partial string UnitCode { get; set; }

    /// <summary>Gets or sets how many of the lots are of it, against the shares of the others.</summary>
    [ObservableProperty]
    public partial string Share { get; set; }

    /// <summary>Gets what the third lot would be called today, or nothing if that cannot be.</summary>
    [ObservableProperty]
    public partial string LotSample { get; private set; } = string.Empty;

    /// <summary>Gets what would be written on the seventh unit of that, or nothing if that cannot be.</summary>
    [ObservableProperty]
    public partial string UnitSample { get; private set; } = string.Empty;

    /// <summary>Gets or sets the steps. The table beside it shows them.</summary>
    internal ValueList<Operation> Route { get; set; }

    /// <summary>Shows what the patterns become.</summary>
    internal void Try(DateTimeOffset day)
    {
        var (lot, unit) = (LotCode.Trim(), UnitCode.Trim());
        LotSample = CodePattern.IsValid(lot) ? CodePattern.Fill(lot, 3, day, _id) : string.Empty;
        UnitSample = CodePattern.IsValid(unit, hasLot: true) ? CodePattern.Fill(unit, 7, day, _id, LotSample) : string.Empty;
    }

    internal override Product? Read()
        => Name.Trim().Length > 0
            && CodePattern.IsValid(LotCode.Trim())
            && CodePattern.IsValid(UnitCode.Trim(), hasLot: true)
            && ProductionNumbers.TryRead("lotSize", LotSize, out int size)
            && ProductionNumbers.TryRead("share", Share, out int share)
            ? new Product { Id = _id, Name = Name.Trim(), LotCode = LotCode.Trim(), UnitCode = UnitCode.Trim(), LotSize = size, Share = share, Route = Route }
            : null;
}

/// <summary>How the factory is kept busy.</summary>
public sealed partial class PlanRow : DefinitionRow<ProductionPlan>
{
    internal PlanRow(ProductionPlan model)
    {
        (ReleaseSeconds, MoveSeconds, HotRate) = (ProductionNumbers.Write(model.ReleaseSeconds), ProductionNumbers.Write(model.MoveSeconds), ProductionNumbers.Write(model.HotRate));
        (MostLots, Lots, Seed) = ($"{model.MostLots}", $"{model.Lots}", model.Seed.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Gets or sets how many seconds after a lot the next one is let into the line.</summary>
    [ObservableProperty]
    public partial string ReleaseSeconds { get; set; }

    /// <summary>Gets or sets how many lots are in the line at the most.</summary>
    [ObservableProperty]
    public partial string MostLots { get; set; }

    /// <summary>Gets or sets how many lots there are in all, or nothing for a factory that never stops.</summary>
    [ObservableProperty]
    public partial string Lots { get; set; }

    /// <summary>Gets or sets how many of a hundred lots are in a hurry.</summary>
    [ObservableProperty]
    public partial string HotRate { get; set; }

    /// <summary>Gets or sets how many seconds a lot is on its way to a machine.</summary>
    [ObservableProperty]
    public partial string MoveSeconds { get; set; }

    /// <summary>Gets or sets the number that chance goes by.</summary>
    [ObservableProperty]
    public partial string Seed { get; set; }

    internal override ProductionPlan? Read()
    {
        var lots = 0;

        return ProductionNumbers.TryRead("releaseSeconds", ReleaseSeconds, out decimal release)
            && ProductionNumbers.TryRead("mostLots", MostLots, out int most)
            && (string.IsNullOrWhiteSpace(Lots) || ProductionNumbers.TryRead("lots", Lots, out lots))
            && ProductionNumbers.TryRead("hotRate", HotRate, out decimal hot)
            && ProductionNumbers.TryRead("moveSeconds", MoveSeconds, out decimal move)
            && int.TryParse(Seed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seed)
            ? new ProductionPlan { ReleaseSeconds = release, MostLots = most, Lots = string.IsNullOrWhiteSpace(Lots) ? null : lots, HotRate = hot, MoveSeconds = move, Seed = seed }
            : null;
    }
}
