// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Barbatos.SecsGemStudio.Domain.Production;

/// <summary>What stands in braces in the fields of a node and is filled in for each lot: <c>{lot.id}</c>.</summary>
/// <remarks>
/// A field that is nothing else has a <see cref="VariableValue"/> with that name, so that a number stays one. Inside a
/// text it is a part of the text. Braces with something else in them are what somebody wrote, and stay.
/// </remarks>
public static partial class Blanks
{
    private static readonly HashSet<string> Numbers = ["lot.size", "step.number", "step.seconds", "step.good", "step.bad", "unit.number"];
    private static readonly HashSet<string> OfTheStepAlone = ["step.name", "step.number", "step.recipe"];

    /// <summary>Gets their names, in the order in which somebody looks for them.</summary>
    public static ValueList<string> All { get; } =
    [
        "lot.id", "lot.product", "lot.size", "lot.hot",
        "step.name", "step.number", "step.recipe", "step.seconds", "step.good", "step.bad", "step.material",
        "unit.code", "unit.number", "unit.good",
        "machine.name", "machine.id",
    ];

    /// <summary>Asks whether a name is one that a lot or its machine has.</summary>
    public static bool IsKnown(string name) => All.Contains(name);

    /// <summary>Asks whether a name looks like one, whether there is one or not.</summary>
    public static bool IsMeant(string name) => Whole().IsMatch($"{{{name}}}");

    /// <summary>Asks whether a name has a value only while the machine has a lot, and not yet when it is made ready.</summary>
    public static bool NeedsLot(string name) => NeedsStep(name) && !OfTheStepAlone.Contains(name);

    /// <summary>Asks whether a name has a value only where a step of a route leads to.</summary>
    public static bool NeedsStep(string name) => !name.StartsWith("machine.", StringComparison.Ordinal);

    /// <summary>Asks whether a text is one and nothing else.</summary>
    public static bool TryRead(string text, [NotNullWhen(true)] out string? name)
    {
        name = Whole().Match(text) is { Success: true } match ? match.Groups[1].Value : null;
        return name is not null;
    }

    /// <summary>Finds the names in a text.</summary>
    public static IEnumerable<string> In(string text) => text.Contains('{', StringComparison.Ordinal) ? Inside().Matches(text).Select(match => match.Groups[1].Value) : [];

    /// <summary>Finds the names in what is in a field.</summary>
    public static IEnumerable<string> In(ParameterValue? value) => value switch
    {
        TextValue text => In(text.Text),
        VariableValue variable when IsMeant(variable.Name) => [variable.Name],
        ListValue list => list.Items.SelectMany(In),
        GroupValue group => group.Fields.SelectMany(field => In(field.Value)),
        _ => [],
    };

    /// <summary>Puts values into a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">Gives the value for a name, or nothing to leave it as it is.</param>
    /// <returns>The same text if there is nothing to fill in.</returns>
    public static string Fill(string text, Func<string, string?> value)
        => text.Contains('{', StringComparison.Ordinal) ? Inside().Replace(text, match => value(match.Groups[1].Value) ?? match.Value) : text;

    /// <summary>Puts something into a text that could be there in a run, for who wants to see whether the rest is right.</summary>
    public static string Sample(string text) => Fill(text, name => Numbers.Contains(name) ? "1" : IsKnown(name) ? "X" : null);

    [GeneratedRegex(@"\{((?:lot|step|unit|machine)\.[a-z]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Inside();

    [GeneratedRegex(@"^\{((?:lot|step|unit|machine)\.[a-z]+)\}$", RegexOptions.CultureInvariant)]
    private static partial Regex Whole();
}
