// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Issues;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>What the inspector shows about one thing.</summary>
public abstract class InspectorPage : ObservableObject
{
    /// <summary>Shows what the project has now.</summary>
    /// <returns>Whether the thing is still there.</returns>
    internal abstract bool Refresh(SimulationProject project);

    /// <summary>Says everything again, in another language.</summary>
    internal virtual void Retell() => OnPropertyChanged(string.Empty);
}

/// <summary>Shows what is selected, and lets somebody change it.</summary>
public sealed partial class InspectorViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly IssuesViewModel _issues;
    private readonly NodeCatalog _catalog;
    private readonly CustomersViewModel _customers;

    /// <summary>Makes it.</summary>
    public InspectorViewModel(ProjectDesk desk, ISelection selection, IStudioTexts texts, IssuesViewModel issues, NodeCatalog catalog, CustomersViewModel customers)
    {
        (_desk, _selection, _texts, _issues, _catalog, _customers) = (desk, selection, texts, issues, catalog, customers);
        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
        _issues.Changed += OnIssuesChanged;
        _customers.PropertyChanged += OnCustomersChanged;
        Turn();
    }

    /// <summary>Gets what it shows, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial InspectorPage? Page { get; private set; }

    /// <summary>Gets a value indicating whether there is nothing to show.</summary>
    public bool IsEmpty => Page is null;

    /// <summary>Gets how much of it the customer has in another way than all, in words, or nothing.</summary>
    [ObservableProperty]
    public partial string Theirs { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether there is any.</summary>
    [ObservableProperty]
    public partial bool HasTheirs { get; private set; }

    private IReadOnlyList<DifferenceRow> Different => [.. _customers.Differences.Where(row => row.Target == Subject)];

    /// <summary>Gets what the page is about.</summary>
    private Selected? Subject => _selection.Current is SelectedEvent { Scenario: { } scenario, Node: { } node } ? new SelectedNodes(scenario, [node]) : _selection.Current;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _selection.Changed -= OnSelectionChanged;
        _texts.Changed -= OnLanguageChanged;
        _issues.Changed -= OnIssuesChanged;
        _customers.PropertyChanged -= OnCustomersChanged;
    }

    /// <summary>Gives the customer what all have of it.</summary>
    [RelayCommand]
    private void AsAll() => _customers.Reset(Different);

    private void OnSelectionChanged(object? sender, EventArgs e) => Turn();

    private void OnCustomersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CustomersViewModel.Differences))
        {
            ShowTheirs();
        }
    }

    private void ShowTheirs()
    {
        var count = Page is null ? 0 : Different.Count;
        HasTheirs = count > 0;
        Theirs = count == 0 ? string.Empty : _texts.Fill("inspector.theirs", ("count", $"{count}"), ("customer", _desk.Customer?.Name ?? string.Empty));
    }

    private void OnDeskChanged(object? sender, EventArgs e)
    {
        if (_desk.Project is not { } project || Page?.Refresh(project) != true)
        {
            Turn();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Page?.Retell();
        ShowTheirs();
        OnIssuesChanged(sender, e);
    }

    private void OnIssuesChanged(object? sender, EventArgs e) => (Page as NodePage)?.Mark(_issues.Found);

    private void Turn()
    {
        InspectorPage? page = _selection.Current switch
        {
            SelectedNodes { Nodes: [var node], Notes: [] } selected => new NodePage(selected.Scenario, node, _desk, _catalog, _texts),
            SelectedNodes { Nodes: [], Notes: [var note] } selected => new NotePage(selected.Scenario, note, _desk, _texts),
            SelectedNodes selected => new ManyNodesPage(selected.Nodes.Count, selected.Notes.Count, _texts),
            SelectedGroup selected => new GroupPage(selected.Scenario, selected.Group, _desk, _texts),
            SelectedEvent { Scenario: { } scenario, Node: { } node } => new NodePage(scenario, node, _desk, _catalog, _texts),
            SelectedEndpoint selected => new EndpointPage(selected.Endpoint, _desk, _selection, _texts),
            SelectedEdge selected => new EdgePage(selected.Scenario, selected.Edge, _desk, _texts),
            SelectedLink selected => new LinkPage(selected.Link, _desk, _selection, _texts),
            SelectedScenario selected => new ScenarioPage(selected.Scenario, _desk, _selection),
            _ => null,
        };

        Page = page is not null && _desk.Project is { } project && page.Refresh(project) ? page : null;
        ShowTheirs();
        OnIssuesChanged(this, EventArgs.Empty);
    }
}

/// <summary>Several steps and notes at once.</summary>
public sealed class ManyNodesPage(int nodes, int notes, IStudioTexts texts) : InspectorPage
{
    /// <summary>Gets what it says.</summary>
    public string Text => notes == 0 ? texts.Fill("inspector.many", ("count", $"{nodes}")) : texts.Fill("inspector.many-notes", ("count", $"{nodes}"), ("notes", $"{notes}"));

    internal override bool Refresh(SimulationProject project) => true;
}
