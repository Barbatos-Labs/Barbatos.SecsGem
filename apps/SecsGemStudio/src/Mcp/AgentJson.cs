// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Shapes;
using Microsoft.Extensions.AI;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>How JSON is written for an agent and read from one.</summary>
internal static class AgentJson
{
    /// <summary>Gets it. A name that means nothing is refused: an agent that made it up has to know.</summary>
    public static JsonSerializerOptions Options { get; } = Make();

    private static readonly AIJsonSchemaCreateOptions Schema = new()
    {
        // What has a converter of its own has no shape of its own there, and "anything" helps nobody.
        TransformSchemaNode = static (context, node) => context.TypeInfo.Type == typeof(ParameterValue)
            ? new JsonObject
            {
                ["description"] = """A text, a number, true or false, a list, or a group of named values. A variable of the scenario is {"$variable":"name"}.""",
            }
            : node,
    };

    /// <summary>Says what a record looks like as JSON.</summary>
    public static JsonElement SchemaOf(Type type) => AIJsonUtilities.CreateJsonSchema(type, serializerOptions: Options, inferenceOptions: Schema);

    private static JsonSerializerOptions Make()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            AllowOutOfOrderMetadataProperties = true,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false), new ParameterValueConverter() },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.MakeReadOnly();
        return options;
    }
}

/// <summary>Something an agent asked for that is not done. The text is for the agent.</summary>
internal sealed class AgentRefusal(string message) : Exception(message);
