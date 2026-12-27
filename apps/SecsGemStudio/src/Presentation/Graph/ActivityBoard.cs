// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>What the steps of all scenarios are doing in a run, whichever scenario is on the canvas.</summary>
internal sealed class ActivityBoard
{
    private readonly Dictionary<NodeRef, NodeActivity> _nodes = [];
    private readonly HashSet<(NodeRef Node, string Port)> _taken = [];

    public NodeActivity Of(NodeRef node) => _nodes.GetValueOrDefault(node);

    public bool IsTaken(NodeRef node, string port) => _taken.Contains((node, port));

    public void Clear()
    {
        _nodes.Clear();
        _taken.Clear();
    }

    /// <summary>Takes note of something that happened.</summary>
    public void Note(TraceEvent happened)
    {
        switch (happened)
        {
            case NodeStarted { Node: { } node }:
                _nodes[node] = NodeActivity.Running;
                break;

            case NodeWaiting { Node: { } node }:
                _nodes[node] = NodeActivity.Waiting;
                break;

            case NodeFinished { Node: { } node } finished:
                _nodes[node] = NodeActivity.Done;

                if (finished.Port is { } port)
                {
                    _taken.Add((node, port));
                }

                break;

            case RunEnded ended:
                if (ended.Result.Reason is { Severity: IssueSeverity.Error, Where: { Scenario: { } scenario, Node: { } failed } })
                {
                    _nodes[new NodeRef(scenario, failed)] = NodeActivity.Failed;
                }

                // Nothing goes on after the end, whatever was going on until then.
                foreach (var node in _nodes.Where(node => node.Value is NodeActivity.Running or NodeActivity.Waiting).Select(node => node.Key).ToList())
                {
                    _nodes[node] = NodeActivity.None;
                }

                break;
        }
    }
}
