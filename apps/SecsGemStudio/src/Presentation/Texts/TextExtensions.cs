// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Presentation.Texts;

/// <summary>The keys of what the domain has names for, and the texts for them.</summary>
public static class TextExtensions
{
    /// <summary>What a field takes, by the sentence that the domain has for it.</summary>
    private static readonly Dictionary<string, ParameterDefinition> Rules = StandardNodes.Catalog.Types
        .SelectMany(type => type.Parameters)
        .DistinctBy(parameter => parameter.Expected())
        .ToDictionary(parameter => parameter.Expected(), StringComparer.Ordinal);

    /// <summary>Gets the key for what a kind of node is called.</summary>
    public static string NodeName(string type) => $"node.{type}.name";

    /// <summary>Gets the key for what a kind of node does.</summary>
    public static string NodeSummary(string type) => $"node.{type}.summary";

    /// <summary>Gets the key for the name of a field.</summary>
    public static string ParameterName(string parameter) => $"parameter.{parameter}";

    /// <summary>Says what an issue is about, in the language of whoever reads it.</summary>
    /// <remarks>
    /// Some of its values are words of ours and not of the project. Those have a key as well, and what has
    /// none stays as it is: a name, a number, or what a library says.
    /// </remarks>
    public static string Of(this IStudioTexts texts, Issue issue)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(issue);
        return texts.Fill($"issue.{issue.Code}", issue.Arguments.Select(argument => (argument.Name, texts.Word(argument.Name, argument.Value))));
    }

    /// <summary>Says how long something takes: with a tenth of a second for as long as that can be read, and as a clock from a minute on.</summary>
    public static string Length(this IStudioTexts texts, TimeSpan time)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return time >= TimeSpan.FromHours(1) ? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : time >= TimeSpan.FromMinutes(1) ? time.ToString(@"m\:ss", CultureInfo.InvariantCulture)
            : $"{time.TotalSeconds.ToString("0.0", texts.Culture)} s";
    }

    /// <summary>Gives the title of a node: what it does, in the language of whoever reads it.</summary>
    public static string TitleOf(this IStudioTexts texts, Node node) => texts.Find(NodeName(node.Type)) ?? node.Type;

    /// <summary>Says what somebody does with a machine: what it is, and with which event, alarm or command.</summary>
    public static string Deed(this IStudioTexts texts, Node deed, SimulationProject? project)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(deed);
        var first = StandardNodes.Catalog.Find(deed.Type)?.Parameters.FirstOrDefault(parameter => parameter.Kind is ParameterKind.Event or ParameterKind.Alarm or ParameterKind.Command);

        return project is not null && first is not null && deed[first.Name] is { } value
            ? $"{texts.TitleOf(deed)}: {new ValueTexts(texts, project, deed.Endpoint is { } id ? project.FindEndpoint(id) : null).Of(first, value)}"
            : texts.TitleOf(deed);
    }

    /// <summary>Gives the name of a port.</summary>
    public static string PortName(this IStudioTexts texts, string port)
        => port.StartsWith("case:", StringComparison.Ordinal) ? port["case:".Length..]
            : port.StartsWith("branch-", StringComparison.Ordinal) ? texts.Fill("port.branch", ("number", port["branch-".Length..]))
            : texts[$"port.{port}"];

    /// <summary>Says what a field takes.</summary>
    public static string Expected(this IStudioTexts texts, ParameterDefinition parameter)
        => texts.Fill(
            $"expected.{parameter.Kind}",
            ("least", $"{parameter.Least}"),
            ("most", $"{parameter.Most}"),
            ("choices", string.Join(", ", parameter.Choices)));

    /// <summary>Gives the key of a phrase that the engine has in an argument: its letters, with hyphens between the words.</summary>
    public static string KeyOf(string phrase)
    {
        var key = new StringBuilder("word.");

        foreach (var letter in phrase)
        {
            if (char.IsAsciiLetterOrDigit(letter))
            {
                key.Append(char.ToLowerInvariant(letter));
            }
            else if (key[^1] is not ('-' or '.'))
            {
                key.Append('-');
            }
        }

        return key.ToString().TrimEnd('-');
    }

    private static string Word(this IStudioTexts texts, string name, string value) => name switch
    {
        "what" => texts.What(value),
        "expected" when Rules.TryGetValue(value, out var rule) => texts.Expected(rule),
        "port" => texts.Find($"port.{value}") ?? value,
        "parameter" => texts.Find(ParameterName(value)) ?? value,
        "type" => texts.Find(NodeName(value)) ?? value,
        "from" or "to" => texts.Find($"kind.{value}") ?? value,
        "mode" => texts.Find($"mode.{value}") ?? value,
        "role" or "reason" or "error" or "rule" or "direction" or "expected" => texts.Find(KeyOf(value)) ?? value,
        _ => value,
    };

    /// <summary>Translates the word before an identifier, and leaves that.</summary>
    private static string What(this IStudioTexts texts, string value)
    {
        if (texts.Find(KeyOf(value)) is { } word)
        {
            return word;
        }

        var space = value.LastIndexOf(' ');
        return space > 0 && texts.Find(KeyOf(value[..space])) is { } before ? $"{before} {value[(space + 1)..]}" : value;
    }
}
