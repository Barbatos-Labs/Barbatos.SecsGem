// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Shapes;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Which files a project has, and how JSON is written in them.</summary>
internal static class ProjectFiles
{
    /// <summary>The schema this Studio writes. It reads this one and all before it.</summary>
    public const int SchemaVersion = 2;

    /// <summary>Who is there and what joins them.</summary>
    public const string Project = IProjectStore.FileName;

    /// <summary>Where everything is on the floor and on the canvas.</summary>
    public const string Layout = "layout.json";

    /// <summary>The folder with what each machine has.</summary>
    public const string EquipmentFolder = "equipment";

    /// <summary>The folder with the scenarios.</summary>
    public const string ScenarioFolder = "scenarios";

    /// <summary>The folder with the messages.</summary>
    public const string MessageFolder = "messages";

    /// <summary>The folder with what is different for each customer.</summary>
    public const string CustomerFolder = "customers";

    /// <summary>The folder with what the factory makes.</summary>
    public const string ProductFolder = "products";

    private static readonly (string Folder, string Extension)[] Folders =
        [(EquipmentFolder, ".json"), (ScenarioFolder, ".json"), (ProductFolder, ".json"), (CustomerFolder, ".json"), (MessageFolder, ".sml")];

    /// <summary>Gets how JSON is written, and how strictly it is read.</summary>
    /// <remarks>
    /// A name that nobody knows is refused. It is a slip of the pen or the work of a newer Studio, and either
    /// would be gone without a word when the project is saved the next time.
    /// </remarks>
    public static JsonSerializerOptions Json { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",

        // The file is read by people, and never as a part of a web page.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false), new ParameterValueConverter() },
    };

    /// <summary>Names the file of a machine.</summary>
    public static string Equipment(string id) => $"{EquipmentFolder}/{id}.json";

    /// <summary>Names the file of a scenario.</summary>
    public static string Scenario(string id) => $"{ScenarioFolder}/{id}.json";

    /// <summary>Names the file of a product.</summary>
    public static string Product(string id) => $"{ProductFolder}/{id}.json";

    /// <summary>Names the file of a customer.</summary>
    public static string Customer(string id) => $"{CustomerFolder}/{id}.json";

    /// <summary>Names the file of a message.</summary>
    public static string Message(string id) => $"{MessageFolder}/{id}.sml";

    /// <summary>Asks whether a project has a file with this path, whatever is in it.</summary>
    public static bool IsOne(string path) => path is Project or Layout || path.Split('/') is [var folder, var name]
        && Folders.Any(known => known.Folder == folder && Path.GetExtension(name) == known.Extension);

    /// <summary>Finds the files in a folder that belong to a project there, whatever is in them.</summary>
    public static IEnumerable<string> Find(string location)
    {
        foreach (var name in new[] { Project, Layout })
        {
            if (File.Exists(Path.Combine(location, name)))
            {
                yield return name;
            }
        }

        foreach (var (folder, extension) in Folders)
        {
            foreach (var name in In(location, folder, extension))
            {
                yield return $"{folder}/{name}{extension}";
            }
        }
    }

    /// <summary>Finds the names of the files in one folder, without their extension, in the same order everywhere.</summary>
    public static IEnumerable<string> In(string location, string folder, string extension)
    {
        var path = Path.Combine(location, folder);

        return !Directory.Exists(path) ? [] : Directory.EnumerateFiles(path)
            .Where(file => Path.GetExtension(file) == extension)
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order(StringComparer.Ordinal);
    }
}
