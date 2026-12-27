// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Frozen;

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>The kinds of node there are.</summary>
public sealed class NodeCatalog
{
    private readonly FrozenDictionary<string, NodeType> _types;

    /// <summary>Makes one.</summary>
    /// <exception cref="ArgumentException">Two types have one key.</exception>
    public NodeCatalog(IEnumerable<NodeType> types)
    {
        Types = types.ToValueList();
        _types = Types.ToFrozenDictionary(type => type.Key, StringComparer.Ordinal);

        if (_types.Count != Types.Count)
        {
            throw new ArgumentException("Two types of node have one key.", nameof(types));
        }
    }

    /// <summary>Gets all of them, in the order they are shown in.</summary>
    public ValueList<NodeType> Types { get; }

    /// <summary>Looks for one.</summary>
    /// <returns>The type, or nothing if this Studio does not know it.</returns>
    public NodeType? Find(string key) => _types.GetValueOrDefault(key);

    /// <summary>Looks for a port of a node.</summary>
    public PortDefinition? FindPort(Node node, string port, PortDirection direction)
        => Find(node.Type)?.PortsOf(node).Find(candidate => candidate.Direction == direction && candidate.Name == port);
}
