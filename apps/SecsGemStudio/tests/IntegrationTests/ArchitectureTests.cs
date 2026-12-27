// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Xml.Linq;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>Which project may know of which. What is not in the table is not allowed.</summary>
public sealed class ArchitectureTests
{
    private const string Prefix = "Barbatos.SecsGemStudio.";

    /// <summary>Each project of Studio, the projects it refers to, and the packages.</summary>
    /// <remarks>
    /// A row is what a project needs and no more, so that one that is not needed any longer goes as well.
    /// A new project fails the test until somebody has written its row, and has thought about it.
    /// </remarks>
    private static readonly Dictionary<string, (string[] Projects, string[] Packages)> Allowed = new()
    {
        ["Domain"] = ([], []),
        ["Simulation.Abstractions"] = (["Domain"], []),
        ["Simulation"] = (
            ["Simulation.Abstractions"],
            ["Microsoft.Extensions.DependencyInjection.Abstractions", "Microsoft.Extensions.Logging.Abstractions"]),

        // The only one that knows the libraries. It is also the only one that may know what is on a wire.
        ["SecsGem"] = (
            ["Simulation.Abstractions", "Barbatos.SecsGem", "Barbatos.SecsGem.Catalog", "Barbatos.SecsGem.Gem"],
            ["Microsoft.Extensions.DependencyInjection"]),
        ["Application.Abstractions"] = (["Domain", "Simulation.Abstractions"], []),
        ["Application"] = (
            ["Application.Abstractions"],
            ["Microsoft.Extensions.DependencyInjection.Abstractions", "Microsoft.Extensions.Logging.Abstractions"]),
        ["Persistence"] = (["Application.Abstractions"], ["Microsoft.Extensions.DependencyInjection.Abstractions"]),
    };

    private static readonly string Repository = FindRepository();
    private static readonly string Studio = Path.Combine(Repository, "apps", "SecsGemStudio");

    [Fact]
    public void AProjectRefersToWhatItsRowSaysAndToNothingElse()
    {
        var projects = Projects(Path.Combine(Studio, "src"));

        Assert.Equal(Allowed.Keys.Order(), projects.Select(ShortName).Order());

        foreach (var project in projects)
        {
            var (allowedProjects, allowedPackages) = Allowed[ShortName(project)];
            Assert.Equal((ShortName(project), string.Join(", ", allowedProjects)), (ShortName(project), string.Join(", ", References(project, "ProjectReference").Select(ShortName))));
            Assert.Equal((ShortName(project), string.Join(", ", allowedPackages)), (ShortName(project), string.Join(", ", References(project, "PackageReference"))));
        }
    }

    [Fact]
    public void ALibraryKnowsNothingOfAnApplication()
    {
        var libraries = Projects(Path.Combine(Repository, "src"));

        Assert.NotEmpty(libraries);
        Assert.All(libraries, library => Assert.DoesNotContain(
            References(library, "ProjectReference").Concat(References(library, "Compile")),
            reference => reference.Split('\\', '/').Contains("apps")));
    }

    [Fact]
    public void NothingIsBuiltOnATrial()
    {
        var projects = Projects(Path.Combine(Studio, "src")).Concat(Projects(Path.Combine(Studio, "tests")));

        Assert.All(projects, project => Assert.DoesNotContain(
            References(project, "ProjectReference").Concat(References(project, "Compile")),
            reference => reference.Contains("spikes", StringComparison.Ordinal)));
    }

    [Fact]
    public void EveryProjectIsInTheSolution()
    {
        var listed = XDocument.Load(Path.Combine(Studio, "SecsGemStudio.slnx")).Descendants("Project").Select(project => (string)project.Attribute("Path")!);
        var there = Projects(Studio).Select(project => Path.GetRelativePath(Studio, project).Replace('\\', '/'));

        Assert.Equal(there.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheDomainNeedsTheRuntimeAndNothingElse()
        => Assert.All(typeof(SimulationProject).Assembly.GetReferencedAssemblies(), reference => Assert.StartsWith("System.", reference.Name, StringComparison.Ordinal));

    /// <summary>
    /// A namespace called Application anywhere above a window hides WPF's class of that name from it, and what
    /// the compiler says then does not lead there.
    /// </summary>
    [Fact]
    public void NoNamespaceHidesAClassOfWpf()
    {
        Assembly[] assemblies =
        [
            typeof(SimulationProject).Assembly, typeof(IProjectSession).Assembly, typeof(EditingServiceCollectionExtensions).Assembly, typeof(PersistenceServiceCollectionExtensions).Assembly,
            typeof(ISimulationEngine).Assembly, typeof(SimulationServiceCollectionExtensions).Assembly, typeof(SecsGemServiceCollectionExtensions).Assembly,
        ];

        Assert.Equal(Allowed.Count, assemblies.Distinct().Count());
        Assert.All(
            assemblies.SelectMany(assembly => assembly.GetTypes()).Select(type => type.Namespace).OfType<string>().Distinct(),
            name => Assert.DoesNotContain("Application", name.Split('.')));
    }

    private static string FindRepository()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Barbatos.SecsGem.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("The tests do not run inside the repository.");
    }

    private static string[] Projects(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true };
        return [.. Directory.EnumerateFiles(folder, "*.csproj", options).Order(StringComparer.Ordinal)];
    }

    private static string ShortName(string project)
    {
        var name = Path.GetFileNameWithoutExtension(project.Replace('\\', '/'));
        return name.StartsWith(Prefix, StringComparison.Ordinal) ? name[Prefix.Length..] : name;
    }

    private static IEnumerable<string> References(string project, string kind)
        => XDocument.Load(project).Descendants(kind).Select(reference => (string?)reference.Attribute("Include")).OfType<string>();
}
