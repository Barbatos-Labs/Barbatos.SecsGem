// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A kind of step that somebody can add.</summary>
public sealed record PaletteItem(NodeType Type, string Name, string Summary, string Group) : IDraggable
{
    /// <inheritdoc/>
    public Dragged Dragged => new DraggedType(Name, Type);

    /// <summary>Gets the group of kinds, for its colour.</summary>
    public string Category => Type.Category;

    /// <summary>Gets the message that it is about, or nothing.</summary>
    public string Messages => Type.Messages;
}

/// <summary>The kinds of step there are, and a search in them.</summary>
public sealed partial class PaletteViewModel : ObservableObject
{
    private readonly NodeCatalog _catalog;
    private readonly IStudioTexts _texts;
    private Func<NodeType, bool>? _fits;

    /// <summary>Makes it.</summary>
    public PaletteViewModel(NodeCatalog catalog, IStudioTexts texts)
    {
        (_catalog, _texts) = (catalog, texts);
        texts.Changed += (_, _) => Fill();
        Fill();
    }

    /// <summary>Gets what fits the search.</summary>
    public ObservableCollection<PaletteItem> Items { get; } = [];

    /// <summary>Gets or sets what somebody looks for: a name, what it does, or a message such as "S2F41".</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets or sets the one that Enter takes.</summary>
    [ObservableProperty]
    public partial PaletteItem? Selected { get; set; }

    /// <summary>Begins another search.</summary>
    /// <param name="fits">Says which steps can be meant, or null if any can.</param>
    public void Begin(Func<NodeType, bool>? fits = null)
    {
        _fits = fits;
        Search = string.Empty;
        Fill();
    }

    /// <summary>Finds the port of a kind of step that goes with another port.</summary>
    internal static PortDefinition? Partner(NodeType type, PortViewModel from) => type.Ports.Find(port => port.Kind == from.Kind && port.Direction != from.Definition.Direction);

    partial void OnSearchChanged(string value) => Fill();

    private void Fill()
    {
        Items.Clear();

        foreach (var type in _catalog.Types.Where(type => _fits?.Invoke(type) != false))
        {
            var item = new PaletteItem(
                type,
                _texts[TextExtensions.NodeName(type.Key)],
                _texts[TextExtensions.NodeSummary(type.Key)],
                _texts[$"category.{type.Category}"]);

            if (Folding.Matches(Search, item.Name, item.Summary, item.Group, item.Messages, type.Key))
            {
                Items.Add(item);
            }
        }

        Selected = Items.FirstOrDefault();
    }
}
