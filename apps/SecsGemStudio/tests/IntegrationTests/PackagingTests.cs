// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using System.Xml.Linq;
using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>
/// What the installer is told of Studio, and what Studio says of itself. barbatos-pack looks at some of it as
/// well, and it is not there for whoever builds this repository without the feed.
/// </summary>
public sealed class PackagingTests
{
    private const string AppInfo = "Barbatos.Wpf.ApplicationModel.AppInfo.";

    private static readonly string Studio = FindStudio();
    private static readonly JsonElement Recipe = Read("Barbatos.SecsGemStudio.json");
    private static readonly JsonElement Installer = Recipe.GetProperty("Targets").GetProperty("InnoSetup");
    private static readonly XDocument App = XDocument.Load(Path.Combine(Studio, "src/App/Barbatos.SecsGemStudio.App.csproj"));

    [Fact]
    public void TheVersionIsTheOneOfStudio()
    {
        var properties = XDocument.Load(Path.Combine(Studio, "Directory.Build.props"));

        Assert.Equal(properties.Descendants("Version").Single().Value, Text(Recipe, "Identity", "Version"));
    }

    /// <summary>
    /// The folder with what somebody has set is called this, and Windows knows by it that a newer one is the same
    /// program. With another one, both are there twice.
    /// </summary>
    [Fact]
    public void WhoItIsHasNotChangedAnywhere()
    {
        const string Id = "{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}";
        var says = App.Descendants("AssemblyMetadata").ToDictionary(item => (string)item.Attribute("Include")!, item => (string)item.Attribute("Value")!);

        Assert.Equal(Id, Text(Recipe, "Identity", "AppGuid"));
        Assert.Equal(Id, Text(Read("identity.lock.json"), "Barbatos.SecsGemStudio", "AppGuid"));
        Assert.Equal(Id, says[AppInfo + "AppId"]);

        // Inno Setup puts this behind it, and without it Studio does not find out when it was installed.
        Assert.Equal(Id + "_is1", says[AppInfo + "UninstallRegistryKey"]);
    }

    [Fact]
    public void ADoubleClickOpensThePackagesThatStudioMakes()
        => Assert.Equal(IProjectPackages.Extension, Text(Assert.Single(Installer.GetProperty("FileAssociations").EnumerateArray()), "Extension"));

    [Fact]
    public void StudioReadsTheLanguageWhereTheInstallerLeavesIt()
        => Assert.Contains($"\"{Text(Installer, "LanguageFile")}\"", File.ReadAllText(Path.Combine(Studio, "src/App/Services/StudioSettings.cs")), StringComparison.Ordinal);

    /// <summary>The logs go with Studio, and the installers that it has fetched. Nothing else does.</summary>
    [Fact]
    public void WhatGoesWithStudioIsWhereItKeepsIt()
    {
        var folders = Installer.GetProperty("UninstallDeleteLocalAppData").EnumerateArray().Select(folder => folder.GetString()!.Split('\\')).ToList();
        string[] users = ["src/App/Services/StudioHelp.cs", "src/App/App.xaml.cs"];

        Assert.Equal(users.Length, folders.Count);
        Assert.All(folders.Zip(users), pair => Assert.Contains(
            $"SpecialFolder.LocalApplicationData), {string.Join(", ", pair.First.Select(name => $"\"{name}\""))})",
            File.ReadAllText(Path.Combine(Studio, pair.Second)), StringComparison.Ordinal));
    }

    /// <summary>Everything that the .zip and the installer are made of is found from the folder of Studio.</summary>
    [Fact]
    public void WhatItNamesIsThere()
    {
        Assert.True(File.Exists(Path.Combine(Studio, Text(Recipe, "Build", "Project"))));
        Assert.All(["barbatos.ico", "barbatos-small.bmp", "barbatos-wizard.bmp"], name => Assert.True(File.Exists(Path.Combine(Studio, "packaging/branding", name))));

        // English comes with the compiler.
        Assert.Equal(["english", "vietnamese"], Installer.GetProperty("Languages").EnumerateArray().Select(language => language.GetString()!));
        Assert.True(File.Exists(Path.Combine(Studio, "packaging/languages/Vietnamese.isl")));
    }

    /// <summary>
    /// Every application of Barbatos Labs has this folder, and in it what goes into its installer. What runs is
    /// in eng, and the version of the engine in .config, where a tool is looked for.
    /// </summary>
    [Fact]
    public void ItHasWhatGoesIntoTheInstallerAndNothingThatRuns()
    {
        Assert.Subset(
            new HashSet<string?>(["Barbatos.SecsGemStudio.json", "identity.lock.json", "branding", "certificates", "languages"]),
            Directory.EnumerateFileSystemEntries(Path.Combine(Studio, "packaging")).Select(Path.GetFileName).ToHashSet());

        Assert.True(File.Exists(Path.Combine(Studio, ".config/dotnet-tools.json")));
    }

    /// <summary>
    /// The feed is private and this repository is not. So there is no token in it, and nobody needs one who only
    /// builds Studio: what is mapped to that feed is the engine and nothing else.
    /// </summary>
    [Fact]
    public void ThePrivateFeedIsForTheEngineAlone()
    {
        var feeds = XDocument.Load(Path.Combine(Studio, "nuget.config"));
        var mapped = feeds.Descendants("packageSource").Single(source => (string?)source.Attribute("key") == "barbatos-internal");

        Assert.Empty(feeds.Descendants("packageSourceCredentials"));
        Assert.Equal(["Barbatos.PackagingEngine.*"], mapped.Elements("package").Select(package => (string)package.Attribute("pattern")!));
        Assert.Equal(["nuget.org"], feeds.Descendants("auditSources").Elements("add").Select(source => (string)source.Attribute("key")!));
    }

    private static string Text(JsonElement from, params string[] path)
        => path.Aggregate(from, (element, name) => element.GetProperty(name)).GetString()!;

    private static JsonElement Read(string name)
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Studio, "packaging", name)),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

        return document.RootElement.Clone();
    }

    private static string FindStudio()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SecsGemStudio.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("The tests do not run inside the folder of Studio.");
    }
}
