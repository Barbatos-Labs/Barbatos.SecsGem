// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What most nodes want from what is around them.</summary>
public static class NodeContexts
{
    /// <summary>Gets what is at an input, which has to be there and of a kind.</summary>
    /// <exception cref="NodeFailedException">It is not.</exception>
    public static T Need<T>(this INodeContext context, string port)
        where T : class
        => context.Input(port) as T ?? throw context.Fail(IssueKinds.NoValue, port, ("port", port));

    /// <summary>Gets a text, or an empty one.</summary>
    public static string Text(this INodeContext context, string parameter) => context[parameter] switch
    {
        null => string.Empty,
        TextValue text => text.Text,
        var other => other.ToString() ?? string.Empty,
    };

    /// <summary>Gets a number that is not less than zero.</summary>
    /// <exception cref="NodeFailedException">There is none.</exception>
    public static uint Count(this INodeContext context, string parameter)
        => context[parameter] is NumberValue { Number: >= 0 and <= uint.MaxValue } number
            ? (uint)number.Number
            : throw context.Fail(IssueKinds.MissingParameter, parameter, ("parameter", parameter));

    /// <summary>Gets a number.</summary>
    /// <exception cref="NodeFailedException">There is none.</exception>
    public static decimal Number(this INodeContext context, string parameter)
        => context[parameter] is NumberValue number ? number.Number : throw context.Fail(IssueKinds.MissingParameter, parameter, ("parameter", parameter));

    /// <summary>Gets a time.</summary>
    /// <exception cref="NodeFailedException">There is none.</exception>
    public static TimeSpan Seconds(this INodeContext context, string parameter)
        => context[parameter] is NumberValue number
            ? TimeSpan.FromTicks((long)(number.Number * TimeSpan.TicksPerSecond))
            : throw context.Fail(IssueKinds.MissingParameter, parameter, ("parameter", parameter));

    /// <summary>Gets a yes or a no. What is not said is a no.</summary>
    public static bool Flag(this INodeContext context, string parameter) => context[parameter] is FlagValue { Flag: true };

    /// <summary>Makes what a node throws when it cannot go on.</summary>
    public static NodeFailedException Fail(this INodeContext context, IssueKind kind, string? member = null, params ReadOnlySpan<(string Name, string Value)> arguments)
        => new(kind.At(context.Where with { Member = member }, arguments));

    /// <summary>Writes a number as everybody writes it.</summary>
    public static string Invariant(this IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);
}
