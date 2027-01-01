// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <content>Where a run stands still, and where it is to.</content>
public sealed partial class ScenarioGraphViewModel
{
    private IReadOnlyList<NodeRef> _stands = [];

    // The scenario to which the canvas has gone after a run, and nobody else has had it go.
    private Id<Scenario>? _followed;

    /// <summary>Gets a value indicating whether there is a breakpoint at any step of the project.</summary>
    public bool HasBreakpoints => _desk.Project is { } project && _breakpoints.All.Any(node => project.FindScenario(node.Scenario)?.FindNode(node.Node) is not null);

    /// <summary>Gets a value indicating whether each of the selected steps that can have a breakpoint has one.</summary>
    public bool IsSelectionBroken => Breakable.Any() && Breakable.All(node => node.HasBreakpoint);

    private IEnumerable<NodeViewModel> Breakable => SelectedNodes.Where(node => node.IsOnAWay);

    /// <summary>Puts a breakpoint at each of the selected steps, or takes theirs away if all of them have one.</summary>
    [RelayCommand]
    private void ToggleBreakpoint()
    {
        if (Scenario is { } scenario)
        {
            _breakpoints.Set(Breakable.Select(node => new NodeRef(scenario.Id, node.Id)).ToList(), !IsSelectionBroken);
        }
    }

    /// <summary>Takes away the one at a step, whether that is selected or not.</summary>
    [RelayCommand]
    private void RemoveBreakpoint(NodeViewModel? node)
    {
        if (node is not null && Scenario is { } scenario)
        {
            _breakpoints.Set([new NodeRef(scenario.Id, node.Id)], isSet: false);
        }
    }

    /// <summary>Takes away every breakpoint of the project.</summary>
    [RelayCommand]
    private void ClearBreakpoints() => _breakpoints.Clear();

    // An agent changes them on a thread of its own.
    private void OnBreakpointsChanged(object? sender, EventArgs e) => _ = _ui.InvokeAsync(ShowBreakpoints);

    private void ShowBreakpoints()
    {
        if (Scenario is { } scenario)
        {
            var all = _breakpoints.All;

            foreach (var node in Nodes)
            {
                node.HasBreakpoint = all.Contains(new NodeRef(scenario.Id, node.Id));
            }
        }
    }

    private void OnRunStateChanged(object? sender, EventArgs e) => Follow();

    /// <summary>Shows where the run stands, and goes there when it has come to stand somewhere else.</summary>
    private void Follow()
    {
        var stands = _feed.Run?.StandsAt ?? [];
        var isElsewhere = stands.Count > 0 && !stands.SequenceEqual(_stands);
        _stands = stands;

        if (isElsewhere)
        {
            var first = stands[0];

            if (Scenario?.Id != first.Scenario)
            {
                Show(first.Scenario);
                _followed = Scenario?.Id;
            }

            if (Scenario?.Id == first.Scenario && _nodes.TryGetValue(first.Node, out var found))
            {
                ShowPlace?.Invoke(this, new ShowPlaceEventArgs(found));
            }
        }

        ShowStands();
    }

    private void ShowStands()
    {
        foreach (var node in Nodes)
        {
            node.IsNext = Scenario is { } scenario && _stands.Contains(new NodeRef(scenario.Id, node.Id));
        }
    }

    /// <summary>Goes back to the scenario that somebody has run, if it was the run that has led away from it.</summary>
    /// <remarks>Otherwise the next run would be of another. Where it failed is where somebody wants to look.</remarks>
    private void Return(RunResult result)
    {
        if (_followed is { } followed && followed == Scenario?.Id && result.Outcome != RunOutcome.Failed && _feed.Run?.Request.Scenario is { } ran)
        {
            Show(ran);
        }

        _followed = null;
    }
}
