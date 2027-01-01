// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Xml.Linq;
using Barbatos.SecsGemStudio.Domain;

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

        // Draws and reads what is printed on a unit, for a machine that scans it and for a window that shows it.
        ["Codes"] = (["Simulation.Abstractions"], ["Microsoft.Extensions.DependencyInjection.Abstractions", "ZXing.Net"]),

        // The only one that knows the libraries. It is also the only one that may know what is on a wire.
        ["SecsGem"] = (
            ["Simulation.Abstractions", "Barbatos.SecsGem", "Barbatos.SecsGem.Catalog", "Barbatos.SecsGem.Gem", "Barbatos.SecsGem.Serialization.Json"],
            ["Microsoft.Extensions.DependencyInjection"]),
        ["Application.Abstractions"] = (["Domain", "Simulation.Abstractions"], []),
        ["Application"] = (
            ["Application.Abstractions"],
            ["Microsoft.Extensions.DependencyInjection.Abstractions", "Microsoft.Extensions.Logging.Abstractions"]),
        ["Persistence"] = (["Application.Abstractions"], ["Microsoft.Extensions.DependencyInjection.Abstractions"]),

        // An agent asks and works through these.
        ["Mcp.Abstractions"] = ([], []),
        ["Mcp"] = (
            ["Application.Abstractions", "Mcp.Abstractions"],
            ["Microsoft.Extensions.DependencyInjection.Abstractions", "Microsoft.Extensions.Logging.Abstractions", "ModelContextProtocol.Extensions.Skills"]),

        // It carries the bytes of an agent. For a build server it is Studio without a window, and puts that together.
        ["Mcp.Bridge"] = (["Application", "Codes", "Persistence", "SecsGem", "Simulation"], ["Microsoft.Extensions.DependencyInjection"]),

        // What is on the screen, without the screen: it is tested where there is none.
        ["Presentation.Abstractions"] = (["Domain"], []),
        ["Presentation"] = (
            ["Application.Abstractions", "Mcp.Abstractions", "Presentation.Abstractions"],
            ["Barbatos.i18n.DependencyInjection", "Barbatos.i18n.Json", "CommunityToolkit.Mvvm", "Markdig"]),

        // Knows which versions of Studio there are. No other one asks anybody outside for anything.
        ["Updates"] = (["Presentation.Abstractions"], ["Microsoft.Extensions.DependencyInjection.Abstractions"]),

        // These three and the app are the only ones that know WPF. One knows the canvas and one the panels, and nobody else does.
        ["Presentation.Docking"] = (["Presentation.Graph"], ["Barbatos.i18n.Wpf", "Dirkster.AvalonDock"]),
        ["Presentation.Graph"] = (["Presentation"], ["Barbatos.i18n.Wpf", "Barbatos.Wpf.Aquarius", "Nodify"]),
        ["Presentation.TopDown"] = (["Presentation"], ["Barbatos.i18n.Wpf", "Barbatos.Wpf.Aquarius"]),

        // Makes the pages of the manual while Studio is built. No other one knows it, and it knows none.
        ["Manual"] = ([], ["Markdig"]),
        ["App"] = (
            ["Application", "Codes", "Manual", "Mcp", "Mcp.Bridge", "Persistence", "Presentation.Docking", "Presentation.Graph", "Presentation.TopDown", "SecsGem", "Simulation", "Updates"],
            ["Barbatos.Wpf.Core"]),
    };

    private static readonly string Repository = FindRepository();
    internal static readonly string Studio = Path.Combine(Repository, "apps", "SecsGemStudio");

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

    /// <summary>A person lets a scenario out to real machines, and what an agent works through does not know how.</summary>
    [Fact]
    public void NeitherAnAgentNorABuildServerKnowsTheWayOut()
    {
        var sources = Projects(Path.Combine(Studio, "src"))
            .Where(project => File.ReadAllText(project).Contains("ModelContextProtocol", StringComparison.Ordinal) || ShortName(project).StartsWith("Mcp", StringComparison.Ordinal))
            .SelectMany(Sources)
            .ToList();

        Assert.NotEmpty(sources);
        Assert.All(sources, source => Assert.DoesNotContain("IOutsideAccess", File.ReadAllText(source), StringComparison.Ordinal));
        Assert.All(sources, source => Assert.DoesNotContain("MayLeaveStudio", File.ReadAllText(source), StringComparison.Ordinal));
    }

    [Fact]
    public void NothingIsBuiltOnATrial()
    {
        var projects = Projects(Path.Combine(Studio, "src")).Concat(Projects(Path.Combine(Studio, "tests")));

        Assert.All(projects, project => Assert.DoesNotContain(
            References(project, "ProjectReference").Concat(References(project, "Compile")),
            reference => reference.Contains("spikes", StringComparison.Ordinal)));
    }

    /// <summary>
    /// But the one that only fetches the compiler of the installer: 70 MB that nobody needs who builds Studio.
    /// </summary>
    [Fact]
    public void EveryProjectIsInTheSolution()
    {
        var listed = XDocument.Load(Path.Combine(Studio, "SecsGemStudio.slnx")).Descendants("Project").Select(project => (string)project.Attribute("Path")!);
        var there = Projects(Studio).Select(project => Path.GetRelativePath(Studio, project).Replace('\\', '/')).Where(project => project != "eng/InnoSetup.csproj");

        Assert.Equal(there.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Somebody who opens the repository finds Studio beside the packages. The spikes are not for them. All of it is
    /// in folders below /apps/, since that is what the workflow that publishes the packages takes out.
    /// </summary>
    [Fact]
    public void TheSolutionOfTheRepositoryHasStudio()
    {
        var projects = XDocument.Load(Path.Combine(Repository, "Barbatos.SecsGem.slnx")).Descendants("Project").ToList();
        var there = projects.Select(project => (string)project.Attribute("Path")!).Where(path => path.StartsWith("apps/", StringComparison.Ordinal));

        Assert.Equal(
            Projects(Path.Combine(Studio, "src")).Concat(Projects(Path.Combine(Studio, "tests"))).Select(project => Path.GetRelativePath(Repository, project).Replace('\\', '/')).Order(StringComparer.Ordinal),
            there.Order(StringComparer.Ordinal));
        Assert.All(projects, project => Assert.Equal(
            ((string)project.Attribute("Path")!).StartsWith("apps/", StringComparison.Ordinal),
            ((string?)project.Parent!.Attribute("Name") ?? string.Empty).StartsWith("/apps/", StringComparison.Ordinal)));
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
        // Read and not loaded: a project of WPF has nothing to load it here.
        foreach (var project in Projects(Path.Combine(Studio, "src")))
        {
            var names = Sources(project).SelectMany(File.ReadLines).Where(line => line.StartsWith("namespace ", StringComparison.Ordinal)).Distinct().ToList();

            // A project without a namespace was not read.
            Assert.NotEmpty(names);
            Assert.All(names, name => Assert.DoesNotContain("Application", name["namespace ".Length..].TrimEnd(';').Split('.')));
        }
    }

    [Fact]
    public void OnlyTheWindowIsMadeOfWpf()
    {
        var withWindows = Projects(Path.Combine(Studio, "src")).Where(project => File.ReadAllText(project).Contains("<UseWPF>true</UseWPF>", StringComparison.Ordinal));

        Assert.Equal(["App", "Presentation.Docking", "Presentation.Graph", "Presentation.TopDown"], withWindows.Select(ShortName).Order());
    }

    /// <summary>The installer is not made with a package that nobody is told of. That is found out on Windows, and here a day earlier.</summary>
    [Fact]
    public void WhoseWorkIsInItIsSaid()
    {
        var named = File.ReadLines(Path.Combine(Studio, "THIRD-PARTY-NOTICES.txt")).Select(line => line.Split("  ")[0]).ToHashSet(StringComparer.Ordinal);
        var used = Projects(Path.Combine(Studio, "src")).SelectMany(project => References(project, "PackageReference")).Distinct().ToList();

        Assert.Contains("ZXing.Net", used);
        Assert.Equal([], used.Except(named));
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

    private static IEnumerable<string> Sources(string project)
        => Directory.EnumerateFiles(Path.GetDirectoryName(project)!, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split('\\', '/').Any(part => part is "bin" or "obj"));

    private static string ShortName(string project)
    {
        var name = Path.GetFileNameWithoutExtension(project.Replace('\\', '/'));
        return name.StartsWith(Prefix, StringComparison.Ordinal) ? name[Prefix.Length..] : name;
    }

    private static IEnumerable<string> References(string project, string kind)
        => XDocument.Load(project).Descendants(kind).Select(reference => (string?)reference.Attribute("Include")).OfType<string>();
}
