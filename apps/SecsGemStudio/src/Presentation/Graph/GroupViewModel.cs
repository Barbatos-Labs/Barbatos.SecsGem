// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A frame around some steps. It is where they are.</summary>
/// <remarks>Folded up it is a small card in the place of its steps, and the lines that go in and out end at its sides.</remarks>
public sealed partial class GroupViewModel : ObservableObject, IWrittenInPlace, IAimedAt
{
    private const double Room = 16;

    // For what stands over a step while it waits.
    private const double RoomAbove = 40;

    private static readonly CanvasPoint Card = new(200, 46);

    // Of many things that go on in it, somebody wants to know of the first of these.
    private static readonly NodeActivity[] Weight = [NodeActivity.Failed, NodeActivity.Waiting, NodeActivity.Running, NodeActivity.Done];

    private readonly ProjectDesk _desk;
    private readonly Id<Scenario> _scenario;
    private readonly IStudioTexts _texts;
    private IReadOnlyList<CanvasItemViewModel> _items = [];
    private bool _isHeld;

    internal GroupViewModel(NodeGroup model, Id<Scenario> scenario, ProjectDesk desk, IStudioTexts texts)
        => (Model, _scenario, _desk, _texts) = (model, scenario, desk, texts);

    /// <summary>Gets the group.</summary>
    public NodeGroup Model { get; private set; }

    /// <summary>Gets its identifier.</summary>
    public Id<NodeGroup> Id => Model.Id;

    /// <summary>Gets its title.</summary>
    public string Title => Model.Title;

    /// <summary>Gets how many steps are in it, in words.</summary>
    public string Count => _texts.Fill("graph.frame-count", ("count", $"{Model.Nodes.Count}"));

    /// <summary>Gets or sets its colour.</summary>
    public CanvasColour Colour
    {
        get => Model.Colour;
        set
        {
            if (value != Model.Colour)
            {
                _desk.Apply("edit.colour", new PutGroup(_scenario, Model with { Colour = value }));
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether only its title is shown.</summary>
    public bool IsCollapsed
    {
        get => Model.IsCollapsed;
        set
        {
            if (value != Model.IsCollapsed)
            {
                _desk.Apply(value ? "edit.fold" : "edit.unfold", new PutGroup(_scenario, Model with { IsCollapsed = value }));
            }
        }
    }

    /// <summary>Gets the steps in it.</summary>
    public IReadOnlyList<NodeViewModel> Nodes { get; private set; } = [];

    /// <summary>Gets how much of the canvas its steps take, with what is written about them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Area))]
    public partial CanvasArea Bounds { get; private set; }

    /// <summary>Gets how much of the canvas it takes as it is shown.</summary>
    public CanvasArea Area => IsCollapsed ? new CanvasArea(Bounds.X, Bounds.Y, Card.X, Card.Y) : Bounds;

    /// <summary>Gets or sets a value indicating whether it is selected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLit))]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets a value indicating whether it, or a step that nobody sees because of it, is selected.</summary>
    public bool IsLit => IsSelected || (IsCollapsed && Nodes.Any(node => node.IsSelected));

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsAimedAt { get; set; }

    /// <summary>Gets what goes on in it.</summary>
    public NodeActivity Activity => Weight.FirstOrDefault(weight => Nodes.Any(node => node.Activity == weight));

    /// <summary>Gets the step that waits, for how long that takes.</summary>
    public NodeViewModel? Waiting => Nodes.FirstOrDefault(node => node.Activity == NodeActivity.Waiting && node.Countdown is not null);

    /// <summary>Gets a value indicating whether the run stands still before one of its steps now.</summary>
    public bool IsStoodAt => Nodes.Any(node => node.IsNext);

    /// <summary>Gets a value indicating whether every run stands still before one of its steps.</summary>
    public bool HasBreakpoint => Nodes.Any(node => node.HasBreakpoint);

    /// <summary>Gets a value indicating whether one of its steps cannot run.</summary>
    public bool HasError => Nodes.Any(node => node.HasError);

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsWriting { get; private set; }

    /// <summary>Gets or sets the title that somebody is writing.</summary>
    [ObservableProperty]
    public partial string Draft { get; set; } = string.Empty;

    /// <summary>Gives where a line that crosses its side goes to when it is folded up.</summary>
    internal CanvasPoint Side(bool isIn) => new(isIn ? Area.X : Area.Right, Area.Middle.Y);

    /// <inheritdoc/>
    public void BeginWriting()
    {
        Draft = Model.Title;
        IsWriting = true;
    }

    /// <inheritdoc/>
    public void EndWriting(bool isKept)
    {
        if (!IsWriting)
        {
            return;
        }

        IsWriting = false;

        if (isKept && Draft.Trim() is { Length: > 0 } title && title != Model.Title)
        {
            _desk.Apply("edit.rename", new PutGroup(_scenario, Model with { Title = title }));
        }
    }

    /// <summary>Takes what the project has now.</summary>
    /// <param name="model">The group.</param>
    /// <param name="nodes">Its steps.</param>
    /// <param name="notes">What is written about them.</param>
    internal void Update(NodeGroup model, IReadOnlyList<NodeViewModel> nodes, IEnumerable<NoteViewModel> notes)
    {
        Unhook();
        (Model, Nodes) = (model, nodes);
        _items = [.. nodes, .. notes];

        foreach (var node in nodes)
        {
            node.Frame = this;
        }

        foreach (var item in _items)
        {
            item.PropertyChanged += OnItemChanged;
        }

        Measure();
        OnPropertyChanged(string.Empty);
        TellPorts();
    }

    internal void Release()
    {
        IsWriting = false;
        Unhook();
    }

    /// <summary>Says everything again, in another language.</summary>
    internal void Retell() => OnPropertyChanged(nameof(Count));

    /// <summary>Lets all of its steps move before it looks where they are.</summary>
    internal void Hold(Action move)
    {
        _isHeld = true;
        move();
        _isHeld = false;
        Measure();
    }

    private void Unhook()
    {
        foreach (var item in _items)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        foreach (var node in Nodes.Where(node => node.Frame == this))
        {
            node.Frame = null;
        }

        TellPorts();
        (_items, Nodes) = ([], []);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(CanvasItemViewModel.Location) or nameof(CanvasItemViewModel.Extent):
                Measure();
                break;

            case nameof(CanvasItemViewModel.IsSelected):
                OnPropertyChanged(nameof(IsLit));
                break;

            case nameof(NodeViewModel.Activity) or nameof(NodeViewModel.Countdown):
                OnPropertyChanged(nameof(Activity));
                OnPropertyChanged(nameof(Waiting));
                break;

            case nameof(NodeViewModel.IsNext):
                OnPropertyChanged(nameof(IsStoodAt));
                break;

            case nameof(NodeViewModel.HasBreakpoint):
                OnPropertyChanged(nameof(HasBreakpoint));
                break;

            case nameof(NodeViewModel.HasError):
                OnPropertyChanged(nameof(HasError));
                break;
        }
    }

    private void Measure()
    {
        if (_isHeld || _items.Count == 0)
        {
            return;
        }

        var all = _items.Select(item => item.Area).Aggregate((one, other) => one.With(other));
        var bounds = new CanvasArea(all.X - Room, all.Y - RoomAbove, all.Width + (2 * Room), all.Height + RoomAbove + Room);

        if (bounds != Bounds)
        {
            Bounds = bounds;

            if (IsCollapsed)
            {
                TellPorts();
            }
        }
    }

    private void TellPorts()
    {
        foreach (var port in Nodes.SelectMany(node => node.Ports))
        {
            port.Move();
        }
    }
}
