// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain.Graph;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A frame around some steps. It is where they are.</summary>
public sealed partial class GroupViewModel : ObservableObject
{
    private const double Room = 16;
    private const double RoomForTitle = 40;

    private IReadOnlyList<NodeViewModel> _nodes = [];

    /// <summary>Gets the group.</summary>
    [ObservableProperty]
    public partial NodeGroup? Model { get; private set; }

    /// <summary>Gets its upper left corner.</summary>
    [ObservableProperty]
    public partial CanvasPoint Location { get; private set; }

    /// <summary>Gets how wide it is.</summary>
    [ObservableProperty]
    public partial double Width { get; private set; }

    /// <summary>Gets how high it is.</summary>
    [ObservableProperty]
    public partial double Height { get; private set; }

    internal void Update(NodeGroup model, IReadOnlyList<NodeViewModel> nodes)
    {
        Model = model;
        Release();
        _nodes = nodes;

        foreach (var node in nodes)
        {
            node.PropertyChanged += OnNodeChanged;
        }

        Measure();
    }

    internal void Release()
    {
        foreach (var node in _nodes)
        {
            node.PropertyChanged -= OnNodeChanged;
        }

        _nodes = [];
    }

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NodeViewModel.Location) or nameof(NodeViewModel.Extent))
        {
            Measure();
        }
    }

    private void Measure()
    {
        if (_nodes.Count == 0)
        {
            return;
        }

        var (left, top) = (_nodes.Min(node => node.Location.X), _nodes.Min(node => node.Location.Y));
        Location = new CanvasPoint(left - Room, top - RoomForTitle);
        Width = _nodes.Max(node => node.Location.X + node.Extent.X) - left + (2 * Room);
        Height = _nodes.Max(node => node.Location.Y + node.Extent.Y) - top + RoomForTitle + Room;
    }
}
