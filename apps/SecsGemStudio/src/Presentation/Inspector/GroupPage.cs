// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A frame: its title, its colour, and the steps in it.</summary>
public sealed partial class GroupPage(Id<Scenario> scenario, Id<NodeGroup> id, ProjectDesk desk, IStudioTexts texts) : InspectorPage
{
    private NodeGroup? _group;
    private bool _isShowing;

    /// <summary>Gets or sets its title.</summary>
    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets its colour.</summary>
    [ObservableProperty]
    public partial CanvasColour Colour { get; set; }

    /// <summary>Gets or sets a value indicating whether only its title is shown.</summary>
    [ObservableProperty]
    public partial bool IsCollapsed { get; set; }

    /// <summary>Gets the steps in it.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StepChoice> Steps { get; private set; } = [];

    internal override bool Refresh(SimulationProject project)
    {
        var home = project.FindScenario(scenario);
        _group = home?.Groups.Find(group => group.Id == id);

        if (home is null || _group is not { } group)
        {
            return false;
        }

        _isShowing = true;
        (Title, Colour, IsCollapsed) = (group.Title, group.Colour, group.IsCollapsed);
        Steps = [.. StepChoice.Of(home, texts).Where(step => step.Node is { } node && group.Nodes.Contains(node))];
        _isShowing = false;
        return true;
    }

    internal override void Retell()
    {
        if (desk.Project is { } project)
        {
            Refresh(project);
        }
    }

    partial void OnTitleChanged(string value) => Put("edit.rename", group => group with { Title = (value ?? string.Empty).Trim() });

    partial void OnColourChanged(CanvasColour value) => Put("edit.colour", group => group with { Colour = value });

    partial void OnIsCollapsedChanged(bool value) => Put(value ? "edit.fold" : "edit.unfold", group => group with { IsCollapsed = value });

    /// <summary>Takes a step out. The last one takes the frame with it.</summary>
    [RelayCommand]
    private void TakeOut(StepChoice step)
    {
        if (_group is { Nodes.Count: 1 })
        {
            Remove();
        }
        else
        {
            Put("edit.take-out", group => group with { Nodes = group.Nodes.RemoveAll(node => node == step.Node) });
        }
    }

    [RelayCommand]
    private void Remove() => desk.Apply("edit.ungroup", new RemoveGroup(scenario, id));

    private void Put(string label, Func<NodeGroup, NodeGroup> change)
    {
        if (!_isShowing && _group is { } group && change(group) is var changed && changed != group && !desk.Apply(label, new PutGroup(scenario, changed)))
        {
            Retell();
        }
    }
}
