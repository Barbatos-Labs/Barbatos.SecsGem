// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

/// <summary>An engine on a clock that a test moves, with nodes for a machine that a test plays.</summary>
internal sealed class Bench : INodeKit, INodeSet
{
    private readonly ISimulationEngine _engine;
    private readonly ConcurrentDictionary<uint, TaskCompletionSource> _events = [];

    /// <summary>Makes one.</summary>
    /// <param name="isOnRealTime">Whether its clock goes by itself. A line is too long to be moved on by hand, and goes a thousand times as fast.</param>
    public Bench(bool isOnRealTime = false)
    {
        _engine = new ServiceCollection()
            .AddSimulation()
            .AddSingleton(isOnRealTime ? TimeProvider.System : Time)
            .AddSingleton<INodeKit>(this)
            .BuildServiceProvider()
            .GetRequiredService<ISimulationEngine>();

        Executors = new Dictionary<string, INodeExecutor>
        {
            ["host.are-you-there"] = new Asking(this),
            ["host.wait-for-event"] = new Waiting(this),
            ["host.on-event"] = new Hearing(this),
        };
    }

    public FakeTimeProvider Time { get; } = new();

    public IReadOnlyDictionary<string, INodeExecutor> Executors { get; }

    /// <summary>Gets what happens when the host asks. It says at which port the node goes on.</summary>
    public Func<IStepContext, string> OnAsk { get; set; } = _ => "done";

    /// <summary>Gets or sets which connection each machine has, or nothing if their links are gone.</summary>
    public int? Connection { get; set; } = 1;

    /// <summary>Gets each wait that ended: the node, from where it looks back, and whether it had seen this before.</summary>
    public ConcurrentQueue<(string Node, long Since, bool HadIt)> Waits { get; } = [];

    /// <summary>Gets the triggers that listen, by event.</summary>
    public ConcurrentDictionary<uint, ITriggerContext> Listening { get; } = [];

    public bool IsDisposed { get; private set; }

    public static SimulationProject Project(params Scenario[] scenarios) => LotStart.Project with { Scenarios = [.. scenarios] };

    public static Scenario Scene(string id, ValueList<Node> nodes, params string[] edges) => LotStart.Draw(id, nodes, edges);

    public static Node Event(string id, string type, uint number)
        => LotStart.Step(id, type, new Field("event", (decimal)number)) with { Endpoint = LotStart.Etcher };

    public static Node Ask(string id) => LotStart.Step(id, "host.are-you-there") with { Endpoint = LotStart.Etcher };

    public static Node Log(string id, string? text = null) => LotStart.Step(id, "check.log", new Field("text", text ?? id));

    public ISimulationRun Start(Scenario scenario, Func<RunRequest, RunRequest>? change = null, params Scenario[] others)
    {
        var request = new RunRequest(Project([scenario, .. others]), scenario.Id);
        return _engine.Start(change is null ? request : change(request));
    }

    public ISimulationRun Start(RunRequest request) => _engine.Start(request);

    public ValueList<Domain.Validation.Issue> WhyNot(RunRequest request) => _engine.WhyNot(request);

    /// <summary>Runs one to its end, which it has to come to without the clock.</summary>
    public async Task<(RunResult Result, ISimulationRun Run)> RunAsync(Scenario scenario, params Scenario[] others)
    {
        var run = Start(scenario, null, others);
        return (await run.Completion, run);
    }

    /// <summary>Has an event happen for the nodes that wait for it.</summary>
    public void Happen(uint number) => Source(number).TrySetResult();

    public INodeSet Open(RunSetup setup) => this;

    public int? ConnectionOf(Id<Endpoint> machine) => Connection;

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }

    private TaskCompletionSource Source(uint number)
        => _events.GetOrAdd(number, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

    private sealed class Asking(Bench bench) : IStep
    {
        public ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken) => new(bench.OnAsk(context));
    }

    private sealed class Waiting(Bench bench) : IStep
    {
        public async ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken)
        {
            var source = bench.Source(context.Count("event"));
            context.Waiting();
            await source.Task.WaitAsync(cancellationToken);
            bench.Waits.Enqueue((context.Node.Id.Value, context.Since, context.HasTaken(source)));
            context.Take(source);
            return "received";
        }
    }

    private sealed class Hearing(Bench bench) : ITrigger
    {
        public IDisposable Listen(ITriggerContext context)
        {
            bench.Listening[context.Count("event")] = context;
            return new Ending(() => bench.Listening.TryRemove(context.Count("event"), out _));
        }

        private sealed class Ending(Action end) : IDisposable
        {
            public void Dispose() => end();
        }
    }
}
