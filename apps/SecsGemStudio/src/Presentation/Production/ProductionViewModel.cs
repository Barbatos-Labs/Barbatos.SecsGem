// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Production;

/// <summary>A product in the list.</summary>
/// <param name="Id">Which one it is.</param>
/// <param name="Name">What people call it.</param>
public sealed record ProductChoice(Id<Product> Id, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>What the factory makes: the products, the way of each through the machines, and how many lots there are.</summary>
public sealed partial class ProductionViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly IStudioTexts _texts;
    private readonly TimeProvider _time;
    private readonly DefinitionTable<Operation> _route;
    private Id<Product>? _product;
    private Id<Product>? _onTheTable;
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public ProductionViewModel(ProjectDesk desk, IStudioTexts texts, TimeProvider time)
    {
        (_desk, _texts, _time) = (desk, texts, time);
        _route = new(
            (item, all) => new OperationRow(item ?? new Operation { Name = _texts.Fill("production.new-step", ("number", $"{all.Count + 1}")) }, _desk.Project!, _texts),
            PutRoute,
            _ => null,
            AimAtRoute,
            (item, other) => item with { Name = other.Name });
        Plan = new PlanRow(new ProductionPlan());
        Follow(Plan, isThere: true);
        _desk.Changed += OnDeskChanged;
        _texts.Changed += OnLanguageChanged;
        _route.PropertyChanged += OnRouteChanged;
        Refresh();
    }

    /// <summary>Gets the products.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ProductChoice> Products { get; private set; } = [];

    /// <summary>Gets a value indicating whether there is any.</summary>
    [ObservableProperty]
    public partial bool HasProducts { get; private set; }

    /// <summary>Gets a value indicating whether a project is open.</summary>
    [ObservableProperty]
    public partial bool HasProject { get; private set; }

    /// <summary>Gets or sets the one that is shown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand), nameof(DuplicateCommand))]
    public partial ProductChoice? Selected { get; set; }

    /// <summary>Gets what there is to set of it.</summary>
    [ObservableProperty]
    public partial ProductRow? Product { get; private set; }

    /// <summary>Gets the steps of its route.</summary>
    public DefinitionTable Route => _route;

    /// <summary>Gets the step that is selected, or null.</summary>
    public OperationRow? Step => _route.Selected as OperationRow;

    /// <summary>Gets how the factory is kept busy.</summary>
    [ObservableProperty]
    public partial PlanRow Plan { get; private set; }

    /// <summary>Gets how long a lot takes for the route, and what holds the others up.</summary>
    [ObservableProperty]
    public partial string Pace { get; private set; } = string.Empty;

    private bool HasSelected => Selected is not null;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _texts.Changed -= OnLanguageChanged;
        _route.PropertyChanged -= OnRouteChanged;
        Follow(Product, isThere: false);
        Follow(Plan, isThere: false);
    }

    /// <summary>Shows a product, and a step of its route.</summary>
    /// <param name="product">The product.</param>
    /// <param name="step">The step, from nought, or null for none.</param>
    public void Show(Id<Product> product, int? step = null)
    {
        Selected = Products.FirstOrDefault(choice => choice.Id == product) ?? Selected;

        if (step is { } number && Selected?.Id == product && number < _route.Rows.Count)
        {
            _route.Selected = _route.Rows[number];
        }
    }

    /// <summary>Makes another product, with a first step on the first machine that there is, so that it can be run at once.</summary>
    [RelayCommand]
    private void Add()
    {
        if (_desk.Project is not { } project)
        {
            return;
        }

        var name = _texts.Fill("production.new-product", ("number", $"{project.Products.Count + 1}"));
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Select(machine => machine.Id).Take(1).ToValueList();

        Put(new Product
        {
            Id = ProjectDesk.NextId<Product>(name, id => project.FindProduct(id) is not null),
            Name = name,
            Route = [new Operation { Name = _texts.Fill("production.new-step", ("number", "1")), Machines = machines }],
        });
    }

    /// <summary>Makes another product that is the same but for its name.</summary>
    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void Duplicate()
    {
        if (_desk.Project is { } project && Selected is { } chosen && project.FindProduct(chosen.Id) is { } product)
        {
            var name = _texts.Fill("production.copy", ("name", product.Name));
            Put(product with { Id = ProjectDesk.NextId<Product>(name, id => project.FindProduct(id) is not null), Name = name });
        }
    }

    /// <summary>Takes the product away that is shown.</summary>
    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void Remove()
    {
        if (Selected is { } product)
        {
            _desk.Apply("edit.remove-product", new RemoveProduct(product.Id));
        }
    }

    partial void OnSelectedChanged(ProductChoice? value)
    {
        if (!_isShowing && value is not null)
        {
            _product = value.Id;
            Refresh();
        }
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    private void OnRouteChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DefinitionTable.Selected))
        {
            OnPropertyChanged(nameof(Step));
        }
    }

    private void Refresh()
    {
        var project = _desk.Project;
        HasProject = project is not null;

        _isShowing = true;
        ProductChoice[] choices = [.. project?.Products.Select(known => new ProductChoice(known.Id, known.Name)) ?? []];

        if (!choices.SequenceEqual(Products))
        {
            Products = choices;
        }

        HasProducts = choices.Length > 0;
        Selected = choices.FirstOrDefault(choice => choice.Id == _product) ?? choices.FirstOrDefault();
        _product = Selected?.Id;
        _isShowing = false;

        var product = _product is { } id ? project?.FindProduct(id) : null;

        // What somebody is writing stays as long as it says the same, and so does the field that they are in.
        if (Product?.Read() is not { } shown || product is null || shown with { Route = product.Route } != product)
        {
            Follow(Product, isThere: false);
            Product = product is null ? null : new ProductRow(product);
            Follow(Product, isThere: true);
        }

        if (product is not null)
        {
            Product!.Route = product.Route;
            Product.Try(_time.GetLocalNow());
        }

        foreach (var row in _route.Rows.Cast<OperationRow>())
        {
            row.Look(project ?? new SimulationProject { Id = Guid.Empty, Name = string.Empty }, _texts);
        }

        _route.Show(product?.Route ?? [], isOfAnother: _product != _onTheTable);
        _onTheTable = _product;

        if (Plan.Read() != (project?.Plan ?? new ProductionPlan()))
        {
            Follow(Plan, isThere: false);
            Plan = new PlanRow(project?.Plan ?? new ProductionPlan());
            Follow(Plan, isThere: true);
        }

        Pace = PaceOf(product, project?.Plan);
    }

    /// <summary>Says how long a lot takes at the least, and how often one can come out at the most if nothing else is made.</summary>
    private string PaceOf(Product? product, ProductionPlan? plan)
    {
        if (product is null || plan is null || product.Route.Count == 0 || product.Route.Any(step => step.Machines.Count == 0))
        {
            return string.Empty;
        }

        var through = product.Route.Sum(step => step.Seconds + plan.MoveSeconds);
        var slowest = product.Route.MaxBy(EachOn)!;

        return _texts.Fill(
            "production.pace",
            ("time", _texts.Length(TimeSpan.FromSeconds((double)through))),
            ("step", slowest.Name),
            ("each", _texts.Length(TimeSpan.FromSeconds((double)EachOn(slowest)))));

        // A machine is waiting for the lot while that is on its way.
        decimal EachOn(Operation step) => (step.Seconds + plan.MoveSeconds) / step.Machines.Count;
    }

    private void Follow(DefinitionRow? row, bool isThere)
    {
        if (row is null)
        {
            return;
        }

        row.PropertyChanged -= OnRowChanged;

        if (isThere)
        {
            row.PropertyChanged += OnRowChanged;
        }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (sender)
        {
            case ProductRow row when e.PropertyName is not (nameof(DefinitionRow.IsWrong) or nameof(ProductRow.LotSample) or nameof(ProductRow.UnitSample)):
                row.Try(_time.GetLocalNow());
                var product = row.Read();
                row.IsWrong = product is null;

                if (product is not null)
                {
                    Put(product);
                }

                break;

            case PlanRow row when e.PropertyName is not nameof(DefinitionRow.IsWrong):
                var plan = row.Read();
                row.IsWrong = plan is null;

                if (plan is not null && plan != _desk.Project?.Plan)
                {
                    _desk.Apply("edit.plan", new SetPlan(plan));
                }

                break;
        }
    }

    private void PutRoute(ValueList<Operation> route)
    {
        if (_product is { } id && _desk.Project?.FindProduct(id) is { } product)
        {
            Put(product with { Route = route });
        }
    }

    private void Put(Product product)
    {
        if (_desk.Project?.FindProduct(product.Id) != product)
        {
            var before = _product;
            _product = product.Id;

            if (!_desk.Apply("edit.product", new PutProduct(product)))
            {
                _product = before;
            }
        }
    }

    /// <summary>A machine goes to a step that it can do, and a scenario to the step that is to run it. Beside all steps each of them begins another one.</summary>
    private DropAim AimAtRoute(Dragged what, DefinitionRow? row)
    {
        switch (what, row)
        {
            case (DraggedMachine { Machine: var machine }, OperationRow step) when step.Has(machine):
                return new DropAim(_texts.Fill("drop.there", ("what", what.Title), ("to", step.Name)), []);

            case (DraggedMachine { Machine: var machine }, OperationRow step) when IsEquipment(machine):
                return One(_texts.Fill("drop.step-machine", ("what", what.Title), ("to", step.Name)), () => step.Set(machine, isTaken: true));

            case (DraggedMachine { Machine: var machine }, null) when IsEquipment(machine):
                return One(_texts.Fill("drop.new-operation", ("what", what.Title)), () => _route.Add(empty => empty with { Machines = [machine] }));

            case (DraggedScenario { Scenario: var scenario }, OperationRow step):
                return new DropAim(
                    _texts.Fill("drop.step-scenario", ("what", what.Title), ("to", step.Name)),
                    [
                        new MenuEntry(_texts["drop.each-lot"], () => step.Run(scenario, isBefore: false)),
                        new MenuEntry(_texts["drop.before-lots"], () => step.Run(scenario, isBefore: true)),
                    ]);

            case (DraggedScenario { Scenario: var scenario }, null):
                return One(_texts.Fill("drop.new-operation", ("what", what.Title)), () => _route.Add(empty => empty with { Name = what.Title, Scenario = scenario }));

            default:
                return new DropAim(_texts["drop.nothing"], []);
        }

        static DropAim One(string text, Action act) => new(text, [new MenuEntry(text, act)]);

        bool IsEquipment(Id<Endpoint> machine) => _desk.Project?.FindEndpoint(machine)?.Role == EndpointRole.Equipment;
    }
}
