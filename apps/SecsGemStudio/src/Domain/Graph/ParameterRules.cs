// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>What may be in a field of which kind.</summary>
public static partial class ParameterRules
{
    /// <summary>Says what a field of this kind takes, in English.</summary>
    public static string Expected(this ParameterDefinition parameter) => parameter.Kind switch
    {
        ParameterKind.Text => "a text",
        ParameterKind.Value => "a text, a number, true or false",
        ParameterKind.Number => "a number",
        ParameterKind.Count => $"a whole number from {parameter.Least} to {parameter.Most}",
        ParameterKind.Flag => "true or false",
        ParameterKind.Seconds => "a number of seconds, more than zero and at most a million",
        ParameterKind.Choice => $"one of {string.Join(", ", parameter.Choices)}",
        ParameterKind.Texts => "a list of texts",
        ParameterKind.Sml => "a text with SML",
        ParameterKind.StreamFunction => "a stream and a function, such as S6F11",
        ParameterKind.Event => "a CEID",
        ParameterKind.Events => "a list of CEIDs",
        ParameterKind.Alarm => "an ALID",
        ParameterKind.Command => "the name of a remote command",
        ParameterKind.Variables => "a list of VIDs",
        ParameterKind.Constants => "a list of ECIDs",
        ParameterKind.NamedValues => "a list of groups with 'name' and 'value'",
        ParameterKind.Reports => "a list of groups with 'id' and 'variables'",
        ParameterKind.EventReports => "a list of groups with 'event' and 'reports'",
        ParameterKind.Scenario => "the identifier of a scenario",
        ParameterKind.MessageTemplate => "the identifier of a message template",
        ParameterKind.ScenarioVariable => "the name of a variable of the scenario",
        _ => throw new ArgumentOutOfRangeException(nameof(parameter), parameter.Kind, "No rule for this kind of field."),
    };

    /// <summary>Asks whether a value belongs into a field.</summary>
    /// <remarks>
    /// A variable of the scenario can stand for one value that is sent or compared. It cannot stand for what
    /// names something of the machine or of the project, because that could not be checked before a run.
    /// </remarks>
    public static bool Takes(this ParameterDefinition parameter, ParameterValue value) => parameter.Kind switch
    {
        ParameterKind.Text => value is TextValue or VariableValue,
        ParameterKind.Value => IsSingle(value),
        ParameterKind.Number => value is NumberValue or VariableValue,
        ParameterKind.Count => IsUInt32(value) && ((NumberValue)value).Number >= parameter.Least && ((NumberValue)value).Number <= parameter.Most,
        ParameterKind.Flag => value is FlagValue or VariableValue,
        ParameterKind.Seconds => value is VariableValue or NumberValue { Number: > 0 and <= 1_000_000 },
        ParameterKind.Choice => value is TextValue word && parameter.Choices.Contains(word.Text),
        ParameterKind.Texts => value is ListValue list && list.Items.All(item => item is TextValue),
        ParameterKind.Sml => value is TextValue,
        ParameterKind.StreamFunction => value is TextValue name && TryReadStreamFunction(name.Text, out _, out _),
        ParameterKind.Event => IsUInt32(value),
        ParameterKind.Alarm => value is NumberValue number && decimal.IsInteger(number.Number) && number.Number is >= 0 and <= ulong.MaxValue,
        ParameterKind.Command => value is TextValue { Text.Length: > 0 },
        ParameterKind.Events or ParameterKind.Variables or ParameterKind.Constants => IsNumbers(value),
        ParameterKind.NamedValues => IsGroups(value, "name", name => name is TextValue { Text.Length: > 0 }, "value", IsSingle),
        ParameterKind.Reports => IsGroups(value, "id", IsUInt32, "variables", IsNumbers),
        ParameterKind.EventReports => IsGroups(value, "event", IsUInt32, "reports", IsNumbers),
        ParameterKind.Scenario or ParameterKind.MessageTemplate => value is TextValue id && Id<Scenario>.IsValid(id.Text),
        ParameterKind.ScenarioVariable => value is TextValue { Text.Length: > 0 },
        _ => false,
    };

    /// <summary>Reads S6F11 as 6 and 11.</summary>
    public static bool TryReadStreamFunction(string text, out byte stream, out byte function)
    {
        function = 0;
        stream = 0;

        return StreamFunction().Match(text) is { Success: true } match
            && byte.TryParse(match.Groups[1].Value, out stream)
            && byte.TryParse(match.Groups[2].Value, out function)
            && stream <= 127;
    }

    /// <summary>Reads a list of numbers that a field has.</summary>
    public static IEnumerable<uint> Numbers(ParameterValue? value)
        => value is ListValue list ? list.Items.OfType<NumberValue>().Select(number => (uint)number.Number) : [];

    /// <summary>Reads the groups of a list that a field has.</summary>
    public static IEnumerable<GroupValue> Groups(ParameterValue? value)
        => value is ListValue list ? list.Items.OfType<GroupValue>() : [];

    private static bool IsSingle(ParameterValue value) => value is TextValue or NumberValue or FlagValue or VariableValue;

    private static bool IsUInt32(ParameterValue value)
        => value is NumberValue number && decimal.IsInteger(number.Number) && number.Number is >= 0 and <= uint.MaxValue;

    private static bool IsNumbers(ParameterValue value) => value is ListValue list && list.Items.All(IsUInt32);

    private static bool IsGroups(ParameterValue value, string first, Func<ParameterValue, bool> isFirst, string second, Func<ParameterValue, bool> isSecond)
        => value is ListValue list && list.Items.All(item =>
            item is GroupValue { Fields.Count: 2 } group
            && group[first] is { } one && isFirst(one)
            && group[second] is { } two && isSecond(two));

    [GeneratedRegex("^S([0-9]{1,3})F([0-9]{1,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex StreamFunction();
}
