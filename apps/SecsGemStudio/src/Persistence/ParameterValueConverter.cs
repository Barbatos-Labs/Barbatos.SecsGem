// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Writes a value as the JSON it looks like.</summary>
/// <remarks>
/// A variable has no counterpart there and is <c>{ "$variable": "lot" }</c>. A field of a group that begins
/// with a dollar itself gets another in front, so that a group is never read as a variable.
/// </remarks>
internal sealed class ParameterValueConverter : JsonConverter<ParameterValue>
{
    private const string Variable = "$variable";

    /// <summary>Gets a value indicating that a null is this converter's to refuse, wherever it stands.</summary>
    public override bool HandleNull => true;

    public override ParameterValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return new TextValue(reader.GetString()!);
            case JsonTokenType.Number:
                return reader.TryGetDecimal(out var number)
                    ? new NumberValue(number)
                    : throw new JsonException("The number is too large.");
            case JsonTokenType.True:
            case JsonTokenType.False:
                return new FlagValue(reader.GetBoolean());
            case JsonTokenType.StartArray:
                var items = new List<ParameterValue>();

                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    items.Add(Read(ref reader, typeToConvert, options));
                }

                return new ListValue(items.ToValueList());
            case JsonTokenType.StartObject:
                return ReadGroup(ref reader, typeToConvert, options);
            default:
                throw new JsonException("Null is not a value here.");
        }
    }

    public override void Write(Utf8JsonWriter writer, ParameterValue value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case TextValue text:
                writer.WriteStringValue(text.Text);
                break;
            case NumberValue number:
                writer.WriteNumberValue(number.Number);
                break;
            case FlagValue flag:
                writer.WriteBooleanValue(flag.Flag);
                break;
            case VariableValue variable:
                writer.WriteStartObject();
                writer.WriteString(Variable, variable.Name);
                writer.WriteEndObject();
                break;
            case ListValue list:
                writer.WriteStartArray();

                foreach (var item in list.Items)
                {
                    Write(writer, item, options);
                }

                writer.WriteEndArray();
                break;
            case GroupValue group:
                writer.WriteStartObject();

                foreach (var field in group.Fields)
                {
                    writer.WritePropertyName(field.Name.StartsWith('$') ? $"${field.Name}" : field.Name);
                    Write(writer, field.Value, options);
                }

                writer.WriteEndObject();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "Nobody wrote how this is saved.");
        }
    }

    private ParameterValue ReadGroup(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var fields = new List<Field>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        string? variable = null;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString()!;

            if (!names.Add(name))
            {
                throw new JsonException($"'{name}' is there twice.");
            }

            reader.Read();

            if (name == Variable && reader.TokenType == JsonTokenType.String)
            {
                variable = reader.GetString();
            }
            else if (name.StartsWith("$$", StringComparison.Ordinal))
            {
                fields.Add(new Field(name[1..], Read(ref reader, typeToConvert, options)));
            }
            else if (name.StartsWith('$'))
            {
                throw new JsonException($"'{name}' means nothing here.");
            }
            else
            {
                fields.Add(new Field(name, Read(ref reader, typeToConvert, options)));
            }
        }

        if (variable is null)
        {
            return new GroupValue(fields.ToValueList());
        }

        return fields.Count == 0 ? new VariableValue(variable) : throw new JsonException($"'{Variable}' stands alone.");
    }
}
