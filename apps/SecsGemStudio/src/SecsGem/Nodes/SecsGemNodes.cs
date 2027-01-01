// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

/// <summary>What the nodes of one run share: the links, each of which is there from its first use on.</summary>
internal sealed partial class SecsGemNodes : INodeSet
{
    private readonly RunSetup _setup;
    private readonly ILoggerFactory? _loggers;
    private readonly ConcurrentDictionary<Id<Link>, Lazy<LinkSession>> _sessions = [];

    public SecsGemNodes(RunSetup setup, ILoggerFactory? loggers)
    {
        _setup = setup;
        _loggers = loggers;
        Executors = new Dictionary<string, INodeExecutor>([.. Links(), .. Hosts(), .. Machines(), .. Messages(), .. Faults()]);
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, INodeExecutor> Executors { get; }

    /// <inheritdoc/>
    public int? ConnectionOf(Id<Endpoint> machine)
        => _sessions.Values.FirstOrDefault(session => session.IsValueCreated && session.Value.MachineEndpoint.Id == machine)?.Value is { IsUp: true } session ? session.Tap.Connection : null;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions.Values.Where(session => session.IsValueCreated))
        {
            await session.Value.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Finds the link to the machine that a node is about.</summary>
    private LinkSession SessionOf(INodeContext context)
    {
        var machine = context.Machine;

        var link = _setup.Project.Links.Find(link => link.Equipment.Endpoint == machine.Id)
            ?? throw context.Fail(IssueKinds.LinkDown, null, ("endpoint", machine.Name), ("error", "there is no link to it."));

        if (link.IsOutside && !_setup.MayLeaveStudio)
        {
            // Nobody comes here without having been asked before the run. This is the last door, and it is locked too.
            throw context.Fail(IssueKinds.OutsideNotAllowed, null);
        }

        return _sessions.GetOrAdd(link.Id, _ => new Lazy<LinkSession>(() => new LinkSession(_setup, link, machine, _loggers))).Value;
    }

    /// <summary>Finds the link, which has to be one that can carry a message now.</summary>
    private LinkSession Selected(INodeContext context, EndpointRole from)
    {
        var session = SessionOf(context);

        if (!session.Side(from).IsOurs)
        {
            var end = from == EndpointRole.Host ? session.Link.Host : session.Link.Equipment;
            throw context.Fail(IssueKinds.NotOurs, null, ("endpoint", context.Project.FindEndpoint(end.Endpoint)?.Name ?? end.Endpoint.Value));
        }

        return session.Side(from).Connection.IsSelected
            ? session
            : throw context.Fail(IssueKinds.LinkDown, null, ("endpoint", session.MachineEndpoint.Name), ("error", "it has not been connected, or no longer is."));
    }

    /// <summary>Says that an answer came which is no SECS-II. The library has told the other end so already.</summary>
    private static void NoteUnreadable(INodeContext context, SecsDecodeException exception)
        => context.Trace.Add(stamp => new IssueNoted(stamp, IssueKinds.Unreadable.At(context.Where, ("error", exception.Message))));

    private static EndpointRole From(INodeContext context) => context.Text("from") == "equipment" ? EndpointRole.Equipment : EndpointRole.Host;

    private static KeyValuePair<string, INodeExecutor> Step(string key, Func<IStepContext, CancellationToken, ValueTask<string?>> run) => new(key, new StepNode(run));

    private static KeyValuePair<string, INodeExecutor> Value(string key, Func<string, INodeContext, object?> read) => new(key, new ValueNode(read));

    private static KeyValuePair<string, INodeExecutor> Trigger(string key, Func<ITriggerContext, IDisposable> listen) => new(key, new TriggerNode(listen));

    private sealed class StepNode(Func<IStepContext, CancellationToken, ValueTask<string?>> run) : IStep
    {
        public ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken) => run(context, cancellationToken);
    }

    private sealed class ValueNode(Func<string, INodeContext, object?> read) : IValue
    {
        public object? Read(string port, INodeContext context) => read(port, context);
    }

    private sealed class TriggerNode(Func<ITriggerContext, IDisposable> listen) : ITrigger
    {
        public IDisposable Listen(ITriggerContext context) => listen(context);
    }
}
