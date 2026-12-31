// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>An arrangement that somebody has kept.</summary>
/// <param name="Name">What they call it.</param>
/// <param name="Where">Where the panels are.</param>
public sealed record OwnArrangement(string Name, Arrangement Where);

/// <summary>Writes arrangements, and reads what was written.</summary>
/// <remarks>Nobody has lost any work when it cannot be read, so it is not worth a message: there are the arrangements that come with Studio.</remarks>
public static class ArrangementText
{
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

        // "kind" is the first member where Studio wrote it. Where somebody else did, it can be anywhere.
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter<StudioPage>(JsonNamingPolicy.CamelCase), new Lists<ArrangedPart>(), new Lists<StudioPage>(), new Lists<ArrangedWindow>(), new Lists<OwnArrangement>() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { NameKinds } },
    };

    /// <summary>Writes an arrangement.</summary>
    public static string Write(Arrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        return JsonSerializer.Serialize(new Kept(Version, arrangement), Options);
    }

    /// <summary>Reads an arrangement, and mends it.</summary>
    /// <returns>The arrangement, or null if there is none that can be read.</returns>
    public static Arrangement? Read(string? text) => Read<Kept>(text) is { Version: Version } kept ? kept.Where.Mend() : null;

    /// <summary>Writes those that somebody has kept.</summary>
    public static string WriteOwn(IEnumerable<OwnArrangement> own) => JsonSerializer.Serialize(new KeptOwn(Version, own.ToValueList()), Options);

    /// <summary>Reads those that somebody has kept, or none.</summary>
    public static IReadOnlyList<OwnArrangement> ReadOwn(string? text) => Read<KeptOwn>(text) is not { Version: Version } kept ? [] :
    [
        .. kept.All.Where(own => !string.IsNullOrWhiteSpace(own.Name)).DistinctBy(own => own.Name).Select(own => own with { Where = own.Where.Mend() }),
    ];

    private static T? Read<T>(string? text)
        where T : class
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<T>(text, Options);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    private static void NameKinds(JsonTypeInfo type)
    {
        if (type.Type == typeof(ArrangedPart))
        {
            type.PolymorphismOptions = new JsonPolymorphismOptions
            {
                TypeDiscriminatorPropertyName = "kind",
                DerivedTypes = { new JsonDerivedType(typeof(ArrangedSplit), "split"), new JsonDerivedType(typeof(ArrangedTabs), "tabs") },
            };
        }
    }

    private sealed record Kept(int Version, Arrangement Where);

    private sealed record KeptOwn(int Version, ValueList<OwnArrangement> All);

    /// <summary>A list of the project's own kind as a list of JSON. One with a hole in it is none.</summary>
    private sealed class Lists<T> : JsonConverter<ValueList<T>>
    {
        public override ValueList<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var items = JsonSerializer.Deserialize<List<T?>>(ref reader, options);
            return items is null || items.Contains(default) && default(T) is null ? throw new JsonException() : items.Select(item => item!).ToValueList();
        }

        public override void Write(Utf8JsonWriter writer, ValueList<T> value, JsonSerializerOptions options) => JsonSerializer.Serialize(writer, value.ToList(), options);
    }
}
