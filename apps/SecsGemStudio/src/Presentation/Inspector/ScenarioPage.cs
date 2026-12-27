// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A scenario: its name, and the variables that its steps share.</summary>
public sealed partial class ScenarioPage(Id<Scenario> id, ProjectDesk desk, ISelection selection) : InspectorPage
{
    private bool _isShowing;

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Gets its variables.</summary>
    public ObservableCollection<PairRow> Variables { get; } = [];

    internal override bool Refresh(SimulationProject project)
    {
        if (project.FindScenario(id) is not { } scenario)
        {
            return false;
        }

        _isShowing = true;
        Name = scenario.Name;

        if (Read() != scenario.Variables)
        {
            Variables.Clear();

            foreach (var variable in scenario.Variables)
            {
                Variables.Add(new PairRow(variable.Name, ValueInput.WriteSingle(variable.Value), Put));
            }
        }

        _isShowing = false;
        return true;
    }

    partial void OnNameChanged(string value)
    {
        if (!_isShowing && !desk.Apply("edit.rename", new RenameScenario(id, (value ?? string.Empty).Trim())) && desk.Project is { } project)
        {
            Refresh(project);
        }
    }

    [RelayCommand]
    private void Add()
    {
        var name = Enumerable.Range(1, int.MaxValue).Select(number => $"variable-{number}").First(name => Variables.All(row => row.Name != name));
        Variables.Add(new PairRow(name, string.Empty, Put));
        Put();
    }

    [RelayCommand]
    private void RemoveVariable(PairRow row)
    {
        Variables.Remove(row);
        Put();
    }

    [RelayCommand]
    private void Remove()
    {
        if (desk.Apply("edit.remove-scenario", new RemoveScenario(id)))
        {
            selection.Select(null);
        }
    }

    private ValueList<ScenarioVariable> Read() => [.. Variables.Select(row => new ScenarioVariable(row.Name.Trim(), ValueInput.Single(row.Value)))];

    private void Put()
    {
        if (!_isShowing)
        {
            desk.Apply("edit.variables", new SetVariables(id, Read()));
        }
    }
}
