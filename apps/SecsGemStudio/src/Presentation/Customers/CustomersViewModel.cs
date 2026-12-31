// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Customers;

/// <summary>Somebody as whom the project can be seen.</summary>
/// <param name="Id">The customer, or null for what all have.</param>
/// <param name="Name">What to call them.</param>
public sealed record CustomerChoice(Id<CustomerProfile>? Id, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>The customers of the project, as which of them it is shown, and what is different for that one.</summary>
public sealed partial class CustomersViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly IPackageExport _export;
    private readonly ScenarioGraphViewModel _graph;
    private readonly NodeCatalog _catalog;
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public CustomersViewModel(ProjectDesk desk, ISelection selection, IStudioTexts texts, IPackageExport export, ScenarioGraphViewModel graph, NodeCatalog catalog)
    {
        (_desk, _selection, _texts, _export, _graph, _catalog) = (desk, selection, texts, export, graph, catalog);
        _desk.Changed += OnDeskChanged;
        _texts.Changed += OnLanguageChanged;
        Refresh();
    }

    /// <summary>Gets everybody as whom the project can be seen. What all have is the first.</summary>
    public ObservableCollection<CustomerChoice> Choices { get; } = [];

    /// <summary>Gets or sets as whom it is.</summary>
    [ObservableProperty]
    public partial CustomerChoice? Shown { get; set; }

    /// <summary>Gets a value indicating whether there is any customer.</summary>
    [ObservableProperty]
    public partial bool HasCustomers { get; private set; }

    /// <summary>Gets a value indicating whether it is shown as one of them has it.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool IsForOne { get; private set; }

    /// <summary>Gets what somebody has to know who changes something now.</summary>
    [ObservableProperty]
    public partial string Banner { get; private set; } = string.Empty;

    /// <summary>Gets or sets the name of the customer.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Gets what is different for them.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DifferenceRow> Differences { get; private set; } = [];

    /// <summary>Gets a value indicating whether nothing is, yet.</summary>
    [ObservableProperty]
    public partial bool IsSame { get; private set; }

    /// <summary>Gets the file that was written last, or nothing.</summary>
    [ObservableProperty]
    public partial string Exported { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    /// <summary>Takes back what is different, so that the customer has it as all have it.</summary>
    internal void Reset(IEnumerable<DifferenceRow> rows)
    {
        if (_desk.State is { Customer: { } customer })
        {
            _desk.Apply("edit.as-all", new ChangeCustomer(rows.Aggregate(customer, (left, row) => row.Without(left))));
        }
    }

    partial void OnShownChanged(CustomerChoice? value)
    {
        // A list that is filled again says for a moment that nobody is chosen.
        if (!_isShowing && value is not null)
        {
            _desk.ShowAs(value.Id);
        }
    }

    partial void OnNameChanged(string value)
    {
        if (!_isShowing && _desk.Customer is { } customer && !_desk.Apply("edit.rename-customer", new RenameCustomer(customer.Id, (value ?? string.Empty).Trim())))
        {
            Refresh();
        }
    }

    [RelayCommand]
    private void ShowAs(CustomerChoice? choice)
    {
        if (choice is not null)
        {
            _desk.ShowAs(choice.Id);
        }
    }

    [RelayCommand]
    private void Add()
    {
        if (_desk.State?.OfAll.Project is not { } project)
        {
            return;
        }

        var name = _texts.Fill("customers.new-name", ("number", $"{project.Customers.Count + 1}"));
        var id = ProjectDesk.NextId<CustomerProfile>(name, id => project.FindCustomer(id) is not null);

        if (_desk.Apply("edit.add-customer", new AddCustomer(new CustomerProfile { Id = id, Name = name })))
        {
            _desk.ShowAs(id);
        }
    }

    [RelayCommand(CanExecute = nameof(IsForOne))]
    private void Remove()
    {
        if (_desk.Customer is { } customer)
        {
            _desk.Apply("edit.remove-customer", new RemoveCustomer(customer.Id));
        }
    }

    [RelayCommand]
    private void Reset(DifferenceRow? row)
    {
        if (row is not null)
        {
            Reset([row]);
        }
    }

    [RelayCommand]
    private void GoTo(DifferenceRow? row)
    {
        switch (row?.Target)
        {
            case SelectedNodes { Nodes: [var node] } step:
                _graph.Show(step.Scenario, node);
                break;

            case { } other:
                _selection.Select(other);
                break;
        }
    }

    /// <summary>Writes a file that somebody else can open, with the project as it is shown and nobody's name but theirs.</summary>
    [RelayCommand]
    private async Task ExportAsync()
    {
        if (_desk.State is { } state)
        {
            Exported = string.Empty;
            Exported = await _export.ExportAsync(state) is { } file ? _texts.Fill("customers.exported", ("file", file)) : string.Empty;
        }
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Exported = string.Empty;
        Refresh();
    }

    private void Refresh()
    {
        _isShowing = true;
        var all = _desk.State?.OfAll.Project;
        CustomerChoice[] choices = [new(null, _texts["customers.all"]), .. all?.Customers.Select(known => new CustomerChoice(known.Id, known.Name)) ?? []];

        if (!choices.SequenceEqual(Choices))
        {
            Choices.Clear();
            Array.ForEach(choices, Choices.Add);
        }

        var customer = _desk.Customer;
        HasCustomers = choices.Length > 1;
        IsForOne = customer is not null;
        Shown = Choices.First(choice => choice.Id == customer?.Id);
        Name = customer?.Name ?? string.Empty;
        Banner = customer is null ? string.Empty : _texts.Fill("customers.banner", ("customer", customer.Name));
        Differences = customer is null || all is null ? [] : Customers.Differences.Of(all, _desk.Project!, customer, _catalog, _texts);
        IsSame = customer is not null && Differences.Count == 0;
        _isShowing = false;
    }
}
