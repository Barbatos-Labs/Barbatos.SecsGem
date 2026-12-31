// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Texts;

/// <summary>Writes what a field holds so that somebody can read it: a CEID with its name, a scenario by its name.</summary>
internal sealed class ValueTexts(IStudioTexts texts, SimulationProject project, Endpoint? machine)
{
    private const int MostLetters = 80;

    private readonly EquipmentDefinition _definition = machine?.Definition ?? EquipmentDefinition.Empty;

    /// <summary>Writes what the fields of a step hold. One with nothing in it is left out.</summary>
    public IReadOnlyList<NodeDetail> Of(Node node, NodeType? type) =>
    [
        .. node.Parameters
            .Select(field => new NodeDetail(texts.Find(TextExtensions.ParameterName(field.Name)) ?? field.Name, Of(type?.Parameters.Find(parameter => parameter.Name == field.Name), field.Value)))
            .Where(detail => detail.Value.Length > 0),
    ];

    public string Of(ParameterDefinition? parameter, ParameterValue value)
    {
        var text = parameter?.Kind switch
        {
            ParameterKind.Flag => value is FlagValue flag ? texts[flag.Flag ? "value.yes" : "value.no"] : value.ToString(),
            ParameterKind.Seconds => value is NumberValue seconds ? $"{seconds} s" : value.ToString(),
            ParameterKind.Choice => texts.Find($"choice.{value}") ?? value.ToString(),
            ParameterKind.Event => Event(value),
            ParameterKind.Alarm => Alarm(value),
            ParameterKind.Events => Many(value, Event),
            ParameterKind.Variables => Many(value, Variable),
            ParameterKind.Constants => Many(value, Constant),
            ParameterKind.Texts => Many(value, item => item.ToString()),
            ParameterKind.NamedValues => Many(value, item => item is GroupValue pair ? $"{pair["name"]} = {pair["value"]}" : item.ToString()),
            ParameterKind.Reports => Many(value, item => item is GroupValue report ? $"{report["id"]}: {Many(report["variables"], Variable)}" : item.ToString(), "; "),
            ParameterKind.EventReports => Many(value, item => item is GroupValue link ? $"{Event(link["event"])}: {Many(link["reports"], report => report.ToString())}" : item.ToString(), "; "),
            ParameterKind.Scenario => Id<Scenario>.TryParse(value.ToString(), out var id) && project.FindScenario(id) is { } scenario ? scenario.Name : value.ToString(),
            _ => value.ToString(),
        };

        text = text?.ReplaceLineEndings(" ") ?? string.Empty;
        return text.Length <= MostLetters ? text : string.Concat(text.AsSpan(0, MostLetters - 1), "…");
    }

    private static string Many(ParameterValue? value, Func<ParameterValue, string?> text, string between = ", ")
        => value is ListValue list ? string.Join(between, list.Items.Select(text)) : value?.ToString() ?? string.Empty;

    private static string Named(ParameterValue? value, string? name) => name is null ? $"{value}" : $"{value} {name}";

    private string Event(ParameterValue? value) => Named(value, value is NumberValue id ? _definition.Events.Find(item => item.Id == id.Number)?.Name : null);

    private string Alarm(ParameterValue? value) => Named(value, value is NumberValue id ? _definition.Alarms.Find(item => item.Id == id.Number)?.Text : null);

    private string Variable(ParameterValue? value) => value is NumberValue id && _definition.Variables.Find(item => item.Id == id.Number) is { } found ? found.Name : $"{value}";

    private string Constant(ParameterValue? value) => value is NumberValue id && _definition.Constants.Find(item => item.Id == id.Number) is { } found ? found.Name : $"{value}";
}
