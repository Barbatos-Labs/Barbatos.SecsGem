// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>The nodes that need no link: what steers, what checks, and what variables hold.</summary>
/// <remarks>A fork, a join, a loop, another scenario and a pass are about the ways themselves, and with those.</remarks>
internal sealed class StandardKit : INodeKit
{
    // One for all runs: none of them keeps anything.
    private static readonly Dictionary<string, INodeExecutor> Executors = new()
    {
        ["flow.start"] = new Step(_ => "next"),
        ["flow.join"] = new Step(_ => "next"),
        ["flow.delay"] = new Delay(),
        ["flow.branch"] = new Step(context => Condition(context) ? "true" : "false"),
        ["flow.chance"] = new Step(context => (decimal)context.Roll() * 100 < context.Number("percent") ? "yes" : "no"),
        ["flow.switch"] = new Step(Case),
        ["flow.set-variable"] = new Step(SetVariable),
        ["lot.reject"] = new Step(Reject),
        ["check.assert"] = new Step(Assert),
        ["check.log"] = new Step(Log),
        ["check.fail"] = new Step(Fail),
        ["data.endpoint"] = new Value(context => context.Machine),
        ["data.variable"] = new Value(context => context.Variable(context.Text("variable"))),
    };

    /// <inheritdoc/>
    public INodeSet Open(RunSetup setup) => new Set();

    private static bool Condition(IStepContext context)
        => ValueComparer.IsTrue(context.Need<ParameterValue>("condition"))
            ?? throw context.Fail(IssueKinds.BadValue, "condition", ("parameter", "condition"), ("value", $"'{context.Input("condition")}'"), ("expected", "true or false, or a number"));

    private static string Reject(IStepContext context)
    {
        context.Reject(context.Text("reason"));
        return "next";
    }

    private static string Case(IStepContext context)
    {
        var value = context.Need<ParameterValue>("value");
        var cases = (context["cases"] as ListValue)?.Items.OfType<TextValue>() ?? [];

        // The whole of a case goes before its parts, so that a value with a comma in it can be one.
        var match = cases.FirstOrDefault(one => ValueComparer.AreEqual(one, value))
            ?? cases.FirstOrDefault(one => one.Text.Split(',', StringSplitOptions.TrimEntries).Any(part => ValueComparer.AreEqual(new TextValue(part), value)));

        return match is null ? "otherwise" : $"case:{match.Text}";
    }

    private static string SetVariable(IStepContext context)
    {
        var value = context.Input("value") as ParameterValue
            ?? context["value"]
            ?? throw context.Fail(IssueKinds.NoValue, "value", ("port", "value"));

        context.SetVariable(context.Text("variable"), value);
        return "next";
    }

    private static string Assert(IStepContext context)
    {
        var left = context.Need<ParameterValue>("left");
        var right = context.Input("right") as ParameterValue ?? context["right"] ?? throw context.Fail(IssueKinds.NoValue, "right", ("port", "right"));
        var comparison = context.Text("operator");

        return ValueComparer.Holds(left, comparison, right)
            ? "next"
            : throw context.Fail(IssueKinds.NotAsExpected, "left", ("left", $"'{left}'"), ("operator", comparison), ("right", $"'{right}'"));
    }

    private static string Log(IStepContext context)
    {
        var parts = new[] { context.Text("text"), context.Input("value")?.ToString() ?? string.Empty };
        var line = string.Join(' ', parts.Where(part => part.Length > 0));
        context.Trace.Add(stamp => new LogWritten(stamp, line));
        return "next";
    }

    private static string Fail(IStepContext context)
    {
        var reason = context.Text("reason");
        throw context.Fail(IssueKinds.Failed, null, ("reason", reason.Length > 0 ? reason : "The scenario says that it failed."));
    }

    private sealed class Step(Func<IStepContext, string?> run) : IStep
    {
        public ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken) => new(run(context));
    }

    private sealed class Value(Func<INodeContext, object?> read) : IValue
    {
        public object? Read(string port, INodeContext context) => read(context);
    }

    private sealed class Delay : IStep
    {
        public async ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken)
        {
            var time = context.Seconds("seconds");
            var over = Task.Delay(time, context.Clock, cancellationToken);
            context.Waiting(time);
            await over.ConfigureAwait(false);
            return "next";
        }
    }

    /// <summary>What a run disposes. The kit itself is not, because a container that disposes at once has to be able to.</summary>
    private sealed class Set : INodeSet
    {
        public IReadOnlyDictionary<string, INodeExecutor> Executors => StandardKit.Executors;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
