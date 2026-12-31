// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A variable of a scenario. Two scenarios that both have it have the same one of these.</summary>
internal sealed class Cell(ParameterValue value)
{
    private ParameterValue _value = value;

    public ParameterValue Value
    {
        get => Volatile.Read(ref _value);
        set => Volatile.Write(ref _value, value);
    }
}

/// <summary>One time that a scenario is gone through, from its start or from a node of another.</summary>
internal sealed class ScenarioRun
{
    /// <summary>How many nodes a way goes through without waiting before it is taken to go in a circle.</summary>
    public const int MostSteps = 100_000;

    /// <summary>How many scenarios can be in one another.</summary>
    public const int MostDepth = 64;

    private readonly SimulationRun _run;
    private readonly int _depth;
    private readonly CancellationTokenSource _ending;
    private readonly Dictionary<string, Cell> _variables;
    private readonly Lock _gate = new();
    private readonly List<Task> _triggered = [];

    private ScenarioRun(SimulationRun run, ScenarioMap map, IReadOnlyDictionary<string, Cell> shared, int depth, CancellationTokenSource ending)
    {
        _run = run;
        _depth = depth;
        _ending = ending;
        Map = map;
        Token = ending.Token;
        _variables = map.Scenario.Variables.DistinctBy(variable => variable.Name).ToDictionary(
            variable => variable.Name,
            variable => shared.GetValueOrDefault(variable.Name) ?? new Cell(variable.Value));
    }

    public ScenarioMap Map { get; }

    /// <summary>Gets what each output had last, for a way that did not come by there itself.</summary>
    public ConcurrentDictionary<PortRef, object> Latest { get; } = [];

    public CancellationToken Token { get; }

    /// <summary>Goes through a scenario.</summary>
    /// <param name="run">The run.</param>
    /// <param name="map">The scenario.</param>
    /// <param name="shared">The variables of who asks for it.</param>
    /// <param name="depth">How many are around it.</param>
    /// <param name="from">What the way that asks for it knows.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>What the way knows afterwards, and whether the scenario said that it passed.</returns>
    public static async Task<(Way Way, bool HasPassed)> RunAsync(
        SimulationRun run,
        ScenarioMap map,
        IReadOnlyDictionary<string, Cell> shared,
        int depth,
        Way from,
        CancellationToken cancellationToken)
    {
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var scenario = new ScenarioRun(run, map, shared, depth, ending);
        var listening = new List<IDisposable>();
        var result = from;

        try
        {
            scenario.Listen(listening);

            if (depth == 0)
            {
                run.Began(scenario);
            }

            var starts = map.Scenario.Nodes.Where(node => node.Type == "flow.start").Select(node => from.Branch(node.Id)).ToArray();

            if (starts.Length > 0)
            {
                result = await new WaySet(scenario).GoAsync(starts).ConfigureAwait(false);
            }
            else if (listening.Count > 0)
            {
                // It only listens, so it is somebody else who says when it is over.
                await Task.Delay(Timeout.InfiniteTimeSpan, ending.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            await scenario.TriggeredAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return (result, ending.IsCancellationRequested);
        }
        finally
        {
            foreach (var trigger in listening)
            {
                trigger.Dispose();
            }

            await ending.CancelAsync().ConfigureAwait(false);
            await scenario.TriggeredAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Does something that is not drawn, on a way of its own and with the variables of this scenario.</summary>
    public async Task<DeedResult> DoAsync(ScenarioMap deed)
    {
        var node = deed.Scenario.Nodes[0];
        var step = _run.Executors.GetValueOrDefault(node.Type) as IStep ?? throw new NodeFailedException(IssueKinds.UnknownType.At(deed.Where(node), ("type", node.Type), ("version", node.TypeVersion.Invariant())));
        var done = _run.Trace.Add(stamp => new DoneByHand(stamp, node));
        var context = new NodeContext(_run, new ScenarioRun(_run, deed, _variables, _depth, _ending), node, deed.TypeOf(node), new Way { At = node.Id, Since = done.Sequence });
        return new DeedResult(await step.RunAsync(context, Token).ConfigureAwait(false));
    }

    public bool IsJoin(Id<Node> id) => Map.Find(id) is { Type: "flow.join", IsDisabled: false };

    public Cell? Variable(string name) => _variables.GetValueOrDefault(name);

    /// <summary>Has a trigger begin a way of its own.</summary>
    public Task Begin(Node trigger, Task? after, IEnumerable<KeyValuePair<PortRef, object>> outputs)
    {
        lock (_gate)
        {
            if (Token.IsCancellationRequested)
            {
                return Task.CompletedTask;
            }

            _triggered.RemoveAll(way => way.IsCompleted);
            var way = FireAsync(trigger, after, outputs);
            _triggered.Add(way);
            return way;
        }
    }

    /// <summary>Does what the node is for that a way is at.</summary>
    /// <returns>Where the way goes on: nowhere, at one node, or at several.</returns>
    public async Task<IReadOnlyList<Id<Node>>> RunNodeAsync(Way way)
    {
        IssueLocation? where = null;

        try
        {
            var node = Map.Find(way.At);
            where = Map.Where(node);
            var type = Map.TypeOf(node);

            if (++way.Steps > MostSteps)
            {
                throw new NodeFailedException(IssueKinds.NeverWaits.At(where, ("count", MostSteps.Invariant())));
            }

            if (node.IsDisabled)
            {
                Token.ThrowIfCancellationRequested();
                return type.WayPast(node) is { } past ? Next(node, past.Name) : [];
            }

            var here = new NodeRef(Map.Scenario.Id, node.Id);
            var step = await _run.Gate.EnterAsync(here, Token).ConfigureAwait(false);
            RunningNode.Current = here;
            var started = _run.Trace.Add(stamp => new NodeStarted(stamp));

            if (type is { NeedsEndpoint: true, IsWait: false })
            {
                way.Since = started.Sequence;
            }

            var ports = type.Key == "flow.fork"
                ? type.PortsOf(node).Where(port => port is { Kind: PortKind.Flow, Direction: PortDirection.Output }).Select(port => port.Name).ToArray()
                : await StepAsync(way, node, type).ConfigureAwait(false) is { } port ? [port] : [];

            _run.Trace.Add(stamp => new NodeFinished(stamp, ports.Length == 1 ? ports[0] : null));
            _run.Gate.Finish(step);

            if (ports is [var only] && Map.After(node, only) is null && type.PortsOf(node).Find(port => port.Name == only) is { IsTrouble: true })
            {
                throw new NodeFailedException(IssueKinds.LeadsNowhere.At(where with { Member = only }, ("port", only)));
            }

            return [.. ports.SelectMany(port => Next(node, port))];
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            return [];
        }
        catch (Exception exception)
        {
            _run.Fail(exception, where ?? new IssueLocation { Scenario = Map.Scenario.Id });
            return [];
        }
    }

    private Id<Node>[] Next(Node node, string port) => Map.After(node, port) is { } next ? [next] : [];

    private async Task<string?> StepAsync(Way way, Node node, NodeType type)
    {
        switch (type.Key)
        {
            case "flow.loop":
                await LoopAsync(way, node, type).ConfigureAwait(false);
                return "done";
            case "flow.scenario":
                await InnerAsync(way, node, type).ConfigureAwait(false);
                return "next";
            case "check.pass":
                await PassAsync().ConfigureAwait(false);
                return null;
            default:
                break;
        }

        if (_run.Executors.GetValueOrDefault(type.Key) is not IStep step)
        {
            throw new NodeFailedException(IssueKinds.UnknownType.At(Map.Where(node), ("type", node.Type), ("version", node.TypeVersion.Invariant())));
        }

        var working = step.RunAsync(new NodeContext(_run, this, node, type, way), Token);

        if (!working.IsCompleted)
        {
            way.Steps = 0;
        }

        return await working.ConfigureAwait(false);
    }

    private async Task LoopAsync(Way way, Node node, NodeType type)
    {
        var context = new NodeContext(_run, this, node, type, way);
        var count = context.Count("count");

        for (uint index = 1; index <= count && index != 0; index++)
        {
            context.Output("index", new NumberValue(index));

            if (Map.After(node, "body") is not { } body || body == node.Id)
            {
                continue;
            }

            way.Absorb(await new WaySet(this, node.Id).GoAsync(way.Branch(body)).ConfigureAwait(false), sameScenario: true);
            Token.ThrowIfCancellationRequested();
        }
    }

    private async Task InnerAsync(Way way, Node node, NodeType type)
    {
        var context = new NodeContext(_run, this, node, type, way);
        var name = context.Text("scenario");

        if (!Id<Scenario>.TryParse(name, out var id) || _run.FindMap(id) is not { } inner)
        {
            throw context.Fail(IssueKinds.NotInProject, "scenario", ("what", "scenario"), ("id", name));
        }

        if (_depth >= MostDepth)
        {
            throw context.Fail(IssueKinds.RunsItself, "scenario", ("way", $"... > {name}"));
        }

        way.Absorb((await RunAsync(_run, inner, _variables, _depth + 1, way, Token).ConfigureAwait(false)).Way, sameScenario: false);
    }

    /// <summary>Ends this scenario, and with it the run if there is none around it.</summary>
    private async Task PassAsync()
    {
        if (_depth == 0)
        {
            _run.End(new RunResult(RunOutcome.Passed));
        }

        await _ending.CancelAsync().ConfigureAwait(false);
    }

    private void Listen(List<IDisposable> listening)
    {
        foreach (var node in Map.Scenario.Nodes.Where(node => !node.IsDisabled))
        {
            try
            {
                if (_run.Executors.GetValueOrDefault(node.Type) is ITrigger trigger)
                {
                    listening.Add(trigger.Listen(new NodeContext(_run, this, node, Map.TypeOf(node), new Way())));
                }
            }
            catch (Exception exception)
            {
                _run.Fail(exception, Map.Where(node));
            }
        }
    }

    private async Task FireAsync(Node trigger, Task? after, IEnumerable<KeyValuePair<PortRef, object>> outputs)
    {
        var way = new Way { Since = _run.Trace.Next };
        way.Outputs = way.Outputs.SetItems(outputs);

        // Off the thread of whoever tells: it is the one that takes messages from the link.
        await Task.Yield();

        if (after is not null)
        {
            await after.WaitAsync(Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        var here = new NodeRef(Map.Scenario.Id, trigger.Id);
        int step;

        try
        {
            step = await _run.Gate.EnterAsync(here, Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            return;
        }

        RunningNode.Current = here;
        _run.Trace.Add(stamp => new NodeStarted(stamp));
        _run.Trace.Add(stamp => new NodeFinished(stamp, "next"));
        RunningNode.Current = null;
        _run.Gate.Finish(step);

        if (Map.After(trigger, "next") is { } next)
        {
            await new WaySet(this).GoAsync(way.Branch(next)).ConfigureAwait(false);
        }
    }

    /// <summary>Waits until no way of a trigger goes any more, those included that begin meanwhile.</summary>
    private async Task TriggeredAsync()
    {
        while (true)
        {
            Task[] going;

            lock (_gate)
            {
                going = [.. _triggered.Where(way => !way.IsCompleted)];
            }

            if (going.Length == 0)
            {
                return;
            }

            await Task.WhenAll(going).ConfigureAwait(false);
        }
    }
}
