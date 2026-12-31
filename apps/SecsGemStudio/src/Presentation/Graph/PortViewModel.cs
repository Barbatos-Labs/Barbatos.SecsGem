// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A port of a step.</summary>
public sealed partial class PortViewModel(NodeViewModel node, PortDefinition definition, IStudioTexts texts) : ObservableObject, IAimedAt
{
    /// <summary>Gets the step.</summary>
    public NodeViewModel Node => node;

    /// <summary>Gets what kind of port it is.</summary>
    public PortDefinition Definition => definition;

    /// <summary>Gets what goes through it, for its colour.</summary>
    public PortKind Kind => definition.Kind;

    /// <summary>Gets a value indicating whether things go in here.</summary>
    public bool IsInput => definition.Direction == PortDirection.Input;

    /// <summary>Gets what a file calls it.</summary>
    public PortRef Reference => new(node.Id, definition.Name);

    /// <summary>Gets what it is called. The way in needs no name: there is only one.</summary>
    public string Title => definition is { Name: "in", Kind: PortKind.Flow } ? string.Empty : texts.PortName(definition.Name);

    /// <summary>Gets or sets a value indicating whether an edge ends here.</summary>
    [ObservableProperty]
    public partial bool IsConnected { get; set; }

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsAimedAt { get; set; }

    /// <summary>Gets or sets where on the canvas an edge ends. The view says so.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Place))]
    public partial CanvasPoint Anchor { get; set; }

    /// <summary>Gets where the lines end that lead to it: at the port, or at the side of the frame that it is folded up in.</summary>
    public CanvasPoint Place => node.Frame is { IsCollapsed: true } frame ? frame.Side(IsInput) : Anchor;

    internal void Move() => OnPropertyChanged(nameof(Place));

    internal void Retell() => OnPropertyChanged(nameof(Title));
}
