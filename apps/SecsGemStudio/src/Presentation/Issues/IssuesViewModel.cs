// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Issues;

/// <summary>Something that is wrong with the project, and where.</summary>
public sealed record IssueRow(Issue Issue, string Text, string Where)
{
    /// <summary>Gets a value indicating whether nothing runs until it is right.</summary>
    public bool IsError => Issue.Severity == IssueSeverity.Error;

    /// <summary>Gets the code of what is wrong.</summary>
    public string Code => Issue.Code;
}

/// <summary>What is wrong with the project.</summary>
/// <remarks>It is looked for beside the thread of the window, after every change. A look that took too long for the next change is dropped.</remarks>
public sealed partial class IssuesViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly IUiThread _ui;
    private readonly IStudioTexts _texts;
    private readonly ISelection _selection;
    private readonly ScenarioGraphViewModel _graph;
    private readonly ProductionViewModel _production;
    private readonly StudioPages _pages;
    private readonly ManualReader _manual;
    private ValueList<Issue> _found = [];

    /// <summary>Makes it.</summary>
    public IssuesViewModel(ProjectDesk desk, IUiThread ui, IStudioTexts texts, ISelection selection, ScenarioGraphViewModel graph, ProductionViewModel production, StudioPages pages, ManualReader manual)
    {
        (_desk, _ui, _texts, _selection, _graph, _production, _pages, _manual) = (desk, ui, texts, selection, graph, production, pages, manual);
        _desk.Changed += OnDeskChanged;
        _texts.Changed += OnLanguageChanged;
        Look();
    }

    /// <summary>Occurs when they were looked for again.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the rows, errors first.</summary>
    public ObservableCollection<IssueRow> Rows { get; } = [];

    /// <summary>Gets how many errors there are.</summary>
    [ObservableProperty]
    public partial int Errors { get; private set; }

    /// <summary>Gets how many warnings there are.</summary>
    [ObservableProperty]
    public partial int Warnings { get; private set; }

    /// <summary>Gets a value indicating whether there is nothing to say.</summary>
    [ObservableProperty]
    public partial bool IsClean { get; private set; } = true;

    /// <summary>Gets what was found.</summary>
    internal ValueList<Issue> Found => _found;

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Look();

    private void OnLanguageChanged(object? sender, EventArgs e) => Show();

    private void Look()
    {
        if (_desk.State is { } state)
        {
            _ = Task.Run(async () =>
            {
                var found = state.Issues;
                await _ui.InvokeAsync(() => Take(state, found)).ConfigureAwait(false);
            });
        }
        else
        {
            _found = [];
            Show();
        }
    }

    private void Take(ProjectState state, ValueList<Issue> found)
    {
        if (_desk.State == state)
        {
            _found = found;
            Show();
        }
    }

    private void Show()
    {
        var rows = _found.OrderByDescending(issue => issue.Severity).Select(issue => new IssueRow(issue, _texts.Of(issue), Place(issue.Where))).ToList();

        if (!rows.SequenceEqual(Rows))
        {
            Rows.Clear();
            rows.ForEach(Rows.Add);
        }

        Errors = rows.Count(row => row.IsError);
        Warnings = rows.Count - Errors;
        IsClean = rows.Count == 0;

        _graph.Mark(_found.Where(issue => issue.Where.Scenario == _graph.Scenario?.Id && issue.Where.Node is not null).ToLookup(issue => issue.Where.Node!.Value));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Says where it is, so that somebody finds it: the scenario and the step, or the machine.</summary>
    private string Place(IssueLocation where)
    {
        var project = _desk.Project;
        var scenario = where.Scenario is { } id ? project?.FindScenario(id) : null;

        return (scenario, where) switch
        {
            ({ } found, { Node: { } node }) when found.FindNode(node) is { } step => $"{found.Name} › {_texts.TitleOf(step)}",
            ({ } found, _) => found.Name,
            (_, { Endpoint: { } endpoint }) => project?.FindEndpoint(endpoint)?.Name ?? endpoint.Value,
            (_, { Link: { } link }) => link.Value,
            (_, { Product: { } made }) when project?.FindProduct(made) is { } product
                => where.Step is { } step && step < product.Route.Count ? $"{product.Name} › {product.Route[step].Name}" : product.Name,
            (_, { IsOfLine: true }) => _texts["issues.plan"],
            _ => where.Member ?? string.Empty,
        };
    }

    /// <summary>Says what a code means and what to do about it. The row has room for one sentence.</summary>
    [RelayCommand]
    private void Explain(IssueRow? row)
    {
        if (row is not null)
        {
            _manual.Show($"codes/{row.Code}");
        }
    }

    [RelayCommand]
    private void GoTo(IssueRow? row)
    {
        switch (row?.Issue.Where)
        {
            case { Scenario: { } scenario, Node: { } node }:
                _graph.Show(scenario, node);
                break;

            case { Scenario: { } scenario }:
                _selection.Select(new SelectedScenario(scenario));
                break;

            case { Link: { } link }:
                _selection.Select(new SelectedLink(link));
                break;

            case { Endpoint: { } endpoint }:
                _selection.Select(new SelectedEndpoint(endpoint));
                break;

            case { IsOfLine: true } where:
                _pages.Show(StudioPage.Production);

                if (where.Product is { } product)
                {
                    _production.Show(product, where.Step);
                }

                break;
        }
    }
}
