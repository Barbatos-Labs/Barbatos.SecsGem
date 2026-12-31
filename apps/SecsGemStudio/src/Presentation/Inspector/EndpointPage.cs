// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A machine or a host: its name and what it looks like.</summary>
public sealed partial class EndpointPage(Id<Endpoint> id, ProjectDesk desk, ISelection selection, IStudioTexts texts) : InspectorPage
{
    private bool _isShowing;

    /// <summary>Gets or sets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether it is a machine, and not a host.</summary>
    [ObservableProperty]
    public partial bool IsMachine { get; private set; }

    /// <summary>Gets the kinds of machine there are.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Choice> Archetypes { get; private set; } = [];

    /// <summary>Gets or sets the kind of machine.</summary>
    [ObservableProperty]
    public partial Choice? Archetype { get; set; }

    /// <summary>Gets or sets what it answers when it is asked for its model.</summary>
    [ObservableProperty]
    public partial string Model { get; set; } = string.Empty;

    /// <summary>Gets or sets what it answers when it is asked for the revision of its software.</summary>
    [ObservableProperty]
    public partial string Revision { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it is a real one, outside Studio.</summary>
    [ObservableProperty]
    public partial bool IsOutside { get; set; }

    internal override bool Refresh(SimulationProject project)
    {
        if (project.FindEndpoint(id) is not { } endpoint)
        {
            return false;
        }

        _isShowing = true;

        if (Archetypes.Count == 0)
        {
            Archetypes = [.. Enum.GetValues<EndpointArchetype>().Select(kind => new Choice(kind.ToString(), texts[$"archetype.{kind}"]))];
        }

        IsMachine = endpoint.Role == EndpointRole.Equipment;
        IsOutside = endpoint.Drive == EndpointDrive.External;
        Archetype = Archetypes.FirstOrDefault(choice => choice.Value.ToString() == endpoint.Archetype.ToString());
        (Name, Model, Revision) = (endpoint.Name, endpoint.Definition.Model, endpoint.Definition.Revision);
        _isShowing = false;
        return true;
    }

    internal override void Retell()
    {
        Archetypes = [];

        if (desk.Project is { } project)
        {
            Refresh(project);
        }

        base.Retell();
    }

    partial void OnNameChanged(string value) => Change("edit.rename", endpoint => endpoint with { Name = (value ?? string.Empty).Trim() });

    partial void OnModelChanged(string value) => Change("edit.machine-data", endpoint => endpoint with { Definition = endpoint.Definition with { Model = (value ?? string.Empty).Trim() } });

    partial void OnRevisionChanged(string value) => Change("edit.machine-data", endpoint => endpoint with { Definition = endpoint.Definition with { Revision = (value ?? string.Empty).Trim() } });

    /// <summary>One that is outside is reached over TCP, and one that is not needs no network. So its links go along.</summary>
    partial void OnIsOutsideChanged(bool value)
    {
        if (_isShowing || desk.Project is not { } project || project.FindEndpoint(id) is not { } endpoint)
        {
            return;
        }

        var links = project.Links.Where(link => link.Joins(id) && link.IsOutside != value && (value || !IsOther(link)));

        if (!desk.Apply(
            value ? "edit.outside" : "edit.inside",
            [
                new ChangeEndpoint(endpoint with { Drive = value ? EndpointDrive.External : EndpointDrive.Simulated }),
                .. links.Select(link => new ChangeLink(LinkPage.Over(link, value))),
            ]))
        {
            Refresh(desk.Project);
        }

        bool IsOther(Link link) => project.FindEndpoint(link.Host.Endpoint == id ? link.Equipment.Endpoint : link.Host.Endpoint) is { Drive: EndpointDrive.External };
    }

    partial void OnArchetypeChanged(Choice? value)
    {
        if (value is not null)
        {
            Change("edit.archetype", endpoint => endpoint with { Archetype = Enum.Parse<EndpointArchetype>(value.Value.ToString()!) });
        }
    }

    [RelayCommand]
    private void Remove()
    {
        if (desk.Apply("edit.remove-machine", new RemoveEndpoint(id)))
        {
            selection.Select(null);
        }
    }

    private void Change(string label, Func<Endpoint, Endpoint> change)
    {
        if (!_isShowing && desk.Project?.FindEndpoint(id) is { } endpoint && !desk.Apply(label, new ChangeEndpoint(change(endpoint))) && desk.Project is { } project)
        {
            Refresh(project);
        }
    }
}
