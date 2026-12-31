// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A machine that somebody can choose.</summary>
public sealed record MachineChoice(Id<Endpoint> Id, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>One step: what it does, the machine it is about, and its fields.</summary>
public sealed partial class NodePage(Id<Scenario> scenario, Id<Node> id, ProjectDesk desk, NodeCatalog catalog, IStudioTexts texts) : InspectorPage
{
    private Node? _model;
    private bool _isShowing;

    /// <summary>Gets what it does.</summary>
    public string Title => _model is null ? string.Empty : texts.TitleOf(_model);

    /// <summary>Gets its explanation.</summary>
    public string Summary => _model is null ? string.Empty : texts.Find(TextExtensions.NodeSummary(_model.Type)) ?? string.Empty;

    /// <summary>Gets the message it is about, or nothing.</summary>
    public string Messages => _model is null ? string.Empty : catalog.Find(_model.Type)?.Messages ?? string.Empty;

    /// <summary>Gets the group of kinds that it belongs to, for its colour.</summary>
    public string Category => _model is null ? string.Empty : catalog.Find(_model.Type)?.Category ?? "unknown";

    /// <summary>Gets a value indicating whether it is about a machine.</summary>
    [ObservableProperty]
    public partial bool NeedsMachine { get; private set; }

    /// <summary>Gets a value indicating whether the machine comes through the port.</summary>
    [ObservableProperty]
    public partial bool IsMachineJoined { get; private set; }

    /// <summary>Gets the machines there are.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MachineChoice> Machines { get; private set; } = [];

    /// <summary>Gets or sets the machine that it is about.</summary>
    [ObservableProperty]
    public partial MachineChoice? Machine { get; set; }

    /// <summary>Gets its fields.</summary>
    public ObservableCollection<ParameterViewModel> Parameters { get; } = [];

    /// <summary>Gets or sets what somebody has written about it.</summary>
    [ObservableProperty]
    public partial string Comment { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it is passed over.</summary>
    [ObservableProperty]
    public partial bool IsDisabled { get; set; }

    /// <summary>Gets what is wrong with it and is not about one of its fields, or null.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    internal override bool Refresh(SimulationProject project)
    {
        if (project.FindScenario(scenario) is not { } place || place.FindNode(id) is not { } node)
        {
            return false;
        }

        _model = node;
        _isShowing = true;

        var type = catalog.Find(node.Type);
        var machine = place.MachineOf(node) is { } about ? project.FindEndpoint(about) : null;
        List<MachineChoice> machines = [.. project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Select(endpoint => new MachineChoice(endpoint.Id, endpoint.Name))];

        NeedsMachine = type?.NeedsEndpoint == true;
        IsMachineJoined = place.Edges.Any(edge => edge.To == new PortRef(id, NodeType.MachinePort));

        if (!machines.SequenceEqual(Machines))
        {
            Machines = machines;
        }

        Machine = Machines.FirstOrDefault(choice => choice.Id == machine?.Id);
        (Comment, IsDisabled) = (node.Comment, node.IsDisabled);

        if (Parameters.Count == 0)
        {
            foreach (var definition in type?.Parameters ?? [])
            {
                Parameters.Add(ParameterViewModel.For(definition, texts, Put));
            }
        }

        var context = new ParameterContext(project, place, node, machine?.Definition ?? EquipmentDefinition.Empty);

        foreach (var parameter in Parameters)
        {
            parameter.Show(context);
            parameter.IsTheirs = desk.Customer?.For(scenario, id).Fields.Any(field => field.Name == parameter.Definition.Name) == true;
        }

        _isShowing = false;
        return true;
    }

    internal override void Retell()
    {
        // The names of what can be chosen are words too, so the fields are made again.
        Parameters.Clear();

        if (desk.Project is { } project)
        {
            Refresh(project);
        }

        base.Retell();
    }

    /// <summary>Puts what was found wrong beside what it is about.</summary>
    internal void Mark(IEnumerable<Issue> issues)
    {
        var mine = issues.Where(issue => issue.Where.Scenario == scenario && issue.Where.Node == id).ToList();

        foreach (var parameter in Parameters)
        {
            parameter.Problem = Lines(mine.Where(issue => issue.Where.Member == parameter.Definition.Name));
        }

        Problem = Lines(mine.Where(issue => Parameters.All(parameter => parameter.Definition.Name != issue.Where.Member)));
    }

    partial void OnMachineChanged(MachineChoice? value)
    {
        if (value is not null && !IsMachineJoined)
        {
            Change("edit.machine", node => node with { Endpoint = value.Id });
        }
    }

    partial void OnCommentChanged(string value) => Change("edit.comment", node => node with { Comment = (value ?? string.Empty).Trim() });

    partial void OnIsDisabledChanged(bool value) => Change("edit.disable", node => node with { IsDisabled = value });

    private string? Lines(IEnumerable<Issue> issues) => string.Join('\n', issues.Select(texts.Of)) is { Length: > 0 } lines ? lines : null;

    private void Put(string name, ParameterValue? value) => Change("edit.parameter", node => node with
    {
        Parameters = value is null ? node.Parameters.RemoveAll(field => field.Name == name)
            : node.Parameters.Find(field => field.Name == name) is null ? node.Parameters.Add(new Field(name, value))
            : node.Parameters.Map(field => field.Name == name ? new Field(name, value) : field),
    });

    private void Change(string label, Func<Node, Node> change)
    {
        // The step as it is now, and not as it was when the page was opened: an agent may have changed it since.
        if (!_isShowing && desk.Project?.FindScenario(scenario)?.FindNode(id) is { } node)
        {
            desk.Apply(label, new ChangeNode(scenario, change(node)));
        }
    }
}
