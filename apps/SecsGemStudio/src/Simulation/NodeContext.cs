// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What a node sees of the run, on the way that came to it.</summary>
internal sealed class NodeContext(SimulationRun run, ScenarioRun scenario, Node node, NodeType type, Way way, int depth = 0) : IStepContext, ITriggerContext
{
    /// <summary>How many values can be made of one another.</summary>
    private const int MostDepth = 256;

    /// <inheritdoc/>
    public Node Node => node;

    /// <inheritdoc/>
    public IssueLocation Where => scenario.Map.Where(node);

    /// <inheritdoc/>
    public SimulationProject Project => run.Request.Project;

    /// <inheritdoc/>
    public TimeProvider Clock => run.Clock;

    /// <inheritdoc/>
    public ITraceSink Trace => run.Trace;

    /// <inheritdoc/>
    public long Since => way.Since;

    /// <inheritdoc/>
    public Endpoint Machine
    {
        get
        {
            var id = scenario.Map.Source(node, NodeType.MachinePort) is { } source ? scenario.Map.Find(source.Node).Endpoint : node.Endpoint;

            // Whoever names no machine means the one that has the lot.
            return (id is null ? scenario.Visit?.Machine : Project.FindEndpoint(id.Value)) ?? throw this.Fail(IssueKinds.NoEndpoint);
        }
    }

    /// <inheritdoc/>
    public ParameterValue? this[string parameter]
    {
        get
        {
            var definition = type.Parameters.Find(parameters => parameters.Name == parameter);
            var written = node[parameter] ?? definition?.Default;

            if (written is null || !IsToFill(written))
            {
                return written;
            }

            var value = Filled(written);

            return definition is null || definition.Takes(value)
                ? value
                : throw this.Fail(IssueKinds.BadValue, parameter, ("parameter", parameter), ("value", $"'{value}'"), ("expected", definition.Expected()));
        }
    }

    /// <inheritdoc/>
    public object? Input(string port)
    {
        if (scenario.Map.Source(node, port) is not { } source)
        {
            return null;
        }

        var from = scenario.Map.Find(source.Node);

        if (run.Executors.GetValueOrDefault(from.Type) is IValue value)
        {
            if (from.IsDisabled)
            {
                return null;
            }

            return depth < MostDepth
                ? value.Read(source.Port, new NodeContext(run, scenario, from, scenario.Map.TypeOf(from), way, depth + 1))
                : throw this.Fail(IssueKinds.GoesInACircle, port);
        }

        return way.Outputs.GetValueOrDefault(source) ?? scenario.Latest.GetValueOrDefault(source);
    }

    /// <inheritdoc/>
    public ParameterValue Variable(string name) => scenario.Variable(name)?.Value
        ?? Blank(name)
        ?? throw (Blanks.IsMeant(name) ? this.Fail(IssueKinds.NoLot, null, ("name", $"{{{name}}}")) : this.Fail(IssueKinds.NoSuchVariable, null, ("name", name)));

    /// <inheritdoc/>
    public string Filled(string text) => Blanks.Fill(text, name => Variable(name).ToString());

    /// <inheritdoc/>
    public void SetVariable(string name, ParameterValue value) => Cell(name).Value = value;

    /// <inheritdoc/>
    public void Output(string port, object value)
    {
        var at = new PortRef(node.Id, port);
        way.Outputs = way.Outputs.SetItem(at, value);
        scenario.Latest[at] = value;
    }

    /// <inheritdoc/>
    public double Roll()
    {
        var here = new NodeRef(scenario.Map.Scenario.Id, node.Id);
        return scenario.Visit?.Roll(here) ?? run.Roll(here);
    }

    /// <inheritdoc/>
    public void Reject(string reason)
    {
        if (scenario.Visit?.Lot is not { } lot || way.Unit is not { } unit)
        {
            throw this.Fail(IssueKinds.NoLot, null, ("name", "{unit.code}"));
        }

        lot.Reject(unit, reason);
    }

    /// <inheritdoc/>
    public bool HasTaken(object what) => way.Taken.Contains(what);

    /// <inheritdoc/>
    public void Take(object what) => way.Taken = way.Taken.Add(what);

    /// <inheritdoc/>
    public void Waiting(TimeSpan? limit = null)
    {
        run.Trace.Add(stamp => new NodeWaiting(stamp, stamp.At + limit));
        way.Working?.End();
    }

    /// <inheritdoc/>
    public Task Begin(Task? after, params ReadOnlySpan<(string Port, object Value)> outputs)
    {
        var values = new List<KeyValuePair<PortRef, object>>(outputs.Length);

        foreach (var (port, value) in outputs)
        {
            var at = new PortRef(node.Id, port);
            scenario.Latest[at] = value;
            values.Add(new(at, value));
        }

        return scenario.Begin(node, after, values);
    }

    /// <inheritdoc/>
    public bool Feeds(string port, string nodeType) => scenario.Map.Feeds(node, port, nodeType);

    private Cell Cell(string name)
        => scenario.Variable(name) ?? throw this.Fail(IssueKinds.NoSuchVariable, null, ("name", name));

    /// <summary>Gives what the lot and its machine have under a name, or nothing.</summary>
    private ParameterValue? Blank(string name) => name switch
    {
        // A step may be about another machine than the one that has the lot.
        "machine.id" or "machine.name" when node.Endpoint is not null || scenario.Map.Source(node, NodeType.MachinePort) is not null => name == "machine.id" ? Machine.Id.Value : Machine.Name,
        _ => scenario.Visit?.Value(name, way.Unit),
    };

    private static bool IsToFill(ParameterValue value) => value switch
    {
        VariableValue => true,
        TextValue text => Blanks.In(text.Text).Any(),
        ListValue list => list.Items.Any(IsToFill),
        GroupValue group => group.Fields.Any(field => IsToFill(field.Value)),
        _ => false,
    };

    private ParameterValue Filled(ParameterValue value) => value switch
    {
        VariableValue variable => Variable(variable.Name),
        TextValue text => Filled(text.Text),
        ListValue list => new ListValue(list.Items.Map(Filled)),
        GroupValue group => new GroupValue(group.Fields.Map(field => new Field(field.Name, Filled(field.Value)))),
        _ => value,
    };
}
