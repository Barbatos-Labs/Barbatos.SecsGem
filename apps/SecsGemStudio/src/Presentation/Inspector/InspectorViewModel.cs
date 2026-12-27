// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Issues;
using CommunityToolkit.Mvvm.ComponentModel;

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

    /// <summary>Makes it.</summary>
    public InspectorViewModel(ProjectDesk desk, ISelection selection, IStudioTexts texts, IssuesViewModel issues, NodeCatalog catalog)
    {
        (_desk, _selection, _texts, _issues, _catalog) = (desk, selection, texts, issues, catalog);
        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
        _issues.Changed += OnIssuesChanged;
        Turn();
    }

    /// <summary>Gets what it shows, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial InspectorPage? Page { get; private set; }

    /// <summary>Gets a value indicating whether there is nothing to show.</summary>
    public bool IsEmpty => Page is null;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _selection.Changed -= OnSelectionChanged;
        _texts.Changed -= OnLanguageChanged;
        _issues.Changed -= OnIssuesChanged;
    }

    private void OnSelectionChanged(object? sender, EventArgs e) => Turn();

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
        OnIssuesChanged(sender, e);
    }

    private void OnIssuesChanged(object? sender, EventArgs e) => (Page as NodePage)?.Mark(_issues.Found);

    private void Turn()
    {
        InspectorPage? page = _selection.Current switch
        {
            SelectedNodes { Nodes: [var node] } selected => new NodePage(selected.Scenario, node, _desk, _catalog, _texts),
            SelectedNodes selected => new ManyNodesPage(selected.Nodes.Count, _texts),
            SelectedEvent { Scenario: { } scenario, Node: { } node } => new NodePage(scenario, node, _desk, _catalog, _texts),
            SelectedEndpoint selected => new EndpointPage(selected.Endpoint, _desk, _selection, _texts),
            SelectedLink selected => new LinkPage(selected.Link, _desk, _selection, _texts),
            SelectedScenario selected => new ScenarioPage(selected.Scenario, _desk, _selection),
            _ => null,
        };

        Page = page is not null && _desk.Project is { } project && page.Refresh(project) ? page : null;
        OnIssuesChanged(this, EventArgs.Empty);
    }
}

/// <summary>Several steps at once.</summary>
public sealed class ManyNodesPage(int count, IStudioTexts texts) : InspectorPage
{
    /// <summary>Gets what it says.</summary>
    public string Text => texts.Fill("inspector.many", ("count", $"{count}"));

    internal override bool Refresh(SimulationProject project) => true;
}
