// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;

namespace Barbatos.SecsGemStudio.Domain.Validation;

/// <summary>How bad it is.</summary>
public enum IssueSeverity
{
    /// <summary>It runs, and probably not as somebody meant it.</summary>
    Warning,

    /// <summary>It cannot run like this, or it was not done.</summary>
    Error,
}

/// <summary>Where it is. What is empty does not matter to it.</summary>
public sealed record IssueLocation
{
    /// <summary>Gets the whole project.</summary>
    public static IssueLocation Project { get; } = new();

    /// <summary>Gets the host or the machine.</summary>
    public Id<Endpoint>? Endpoint { get; init; }

    /// <summary>Gets the link.</summary>
    public Id<Link>? Link { get; init; }

    /// <summary>Gets the scenario.</summary>
    public Id<Graph.Scenario>? Scenario { get; init; }

    /// <summary>Gets the node in that scenario.</summary>
    public Id<Graph.Node>? Node { get; init; }

    /// <summary>Gets the port or the field of it.</summary>
    public string? Member { get; init; }

    /// <summary>Gets what the factory makes, if it is about how that is made.</summary>
    public Id<Production.Product>? Product { get; init; }

    /// <summary>Gets the step of its route, from nought.</summary>
    public int? Step { get; init; }

    /// <summary>Gets a value indicating whether it is about what the factory makes, or about how it is kept busy.</summary>
    /// <remarks>A scenario that somebody tries by itself does not mind.</remarks>
    public bool IsOfLine => Product is not null || Member?.StartsWith(ProductionCheck.Plan, StringComparison.Ordinal) == true;

    /// <summary>Gets the customer whose differences it is about, if it is about those.</summary>
    public Id<Customers.CustomerProfile>? Customer { get; init; }
}

/// <summary>One thing that can be wrong.</summary>
/// <param name="Code">What names it for good. A window finds its own words by it.</param>
/// <param name="Severity">How bad it is.</param>
/// <param name="Text">What it says in English, with the names of its arguments in braces.</param>
public sealed partial record IssueKind(string Code, IssueSeverity Severity, string Text)
{
    /// <summary>Gets the names in braces.</summary>
    public IEnumerable<string> ArgumentNames => Braces().Matches(Text).Select(match => match.Groups[1].Value).Distinct();

    /// <summary>Says that this is wrong somewhere.</summary>
    public Issue At(IssueLocation where, params ReadOnlySpan<(string Name, string Value)> arguments) => new()
    {
        Kind = this,
        Where = where,
        Arguments = ValueList.Create(arguments),
    };

    [GeneratedRegex(@"\{(\w+)\}")]
    internal static partial Regex Braces();
}

/// <summary>Something that is wrong, and where.</summary>
public sealed record Issue
{
    /// <summary>Gets what it is.</summary>
    public required IssueKind Kind { get; init; }

    /// <summary>Gets where it is.</summary>
    public required IssueLocation Where { get; init; }

    /// <summary>Gets what belongs into the braces of the text.</summary>
    public ValueList<(string Name, string Value)> Arguments { get; init; } = [];

    /// <summary>Gets what names the kind.</summary>
    public string Code => Kind.Code;

    /// <summary>Gets how bad it is.</summary>
    public IssueSeverity Severity => Kind.Severity;

    /// <summary>Gets what it says in English.</summary>
    /// <remarks>Each argument is put in once: one that has braces in it itself stays as it is.</remarks>
    public string Message => IssueKind.Braces().Replace(Kind.Text, match =>
        Arguments.FirstOrDefault(argument => argument.Name == match.Groups[1].Value).Value ?? match.Value);

    /// <inheritdoc/>
    public override string ToString() => $"{Code}: {Message}";
}
