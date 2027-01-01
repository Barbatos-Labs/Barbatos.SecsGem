// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Mcp;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Issues;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>All of Studio but its window. A test runs on the thread that the window would have.</summary>
internal sealed class Desk : IAsyncDisposable
{
    private static readonly TimeSpan MostPatience = TimeSpan.FromSeconds(60);

    private readonly ServiceProvider _services;

    private Desk(IUiThread thread, string culture, ScriptedRuns? runs = null)
    {
        var services = new ServiceCollection()
            .AddStudioPersistence()
            .AddSimulation()
            .AddStudioCodes()
            .AddStudioSecsGem()
            .AddStudioRunning()
            .AddStudioPresentation(culture)
            .AddSingleton<IAgentHost>(Agents)
            .AddSingleton<TimeProvider>(Time)
            .AddSingleton(thread)
            .AddSingleton<IStudioDialogs>(Dialogs)
            .AddSingleton<IStudioSettings>(Settings)
            .AddSingleton<IStudioClipboard>(Clipboard)
            .AddSingleton<IStudioHelp>(Help)
            .AddSingleton<IStudioReleases>(Releases)
            .AddSingleton<IStudioInstaller>(Installer);

        if (runs is not null)
        {
            services.AddSingleton<IRunControl>(runs);
        }

        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public FakeTimeProvider Time { get; } = new();

    public TestDialogs Dialogs { get; } = new();

    public TestSettings Settings { get; } = new();

    public TestAgents Agents { get; } = new();

    public TestHelp Help { get; } = new();

    public TestReleases Releases { get; } = new();

    public TestInstaller Installer { get; } = new();

    public TestClipboard Clipboard { get; } = new();

    public IStudioTexts Texts => Get<IStudioTexts>();

    public IProjectSession Session => Get<IProjectSession>();

    public ISelection Selection => Get<ISelection>();

    public ProjectDesk Project => Get<ProjectDesk>();

    public Notice Notice => Get<Notice>();

    public ScenarioGraphViewModel Graph => Get<ScenarioGraphViewModel>();

    public PaletteViewModel Palette => Get<PaletteViewModel>();

    public InspectorViewModel Inspector => Get<InspectorViewModel>();

    public IssuesViewModel Issues => Get<IssuesViewModel>();

    public MachineViewModel Machine => Get<MachineViewModel>();

    public MessagesViewModel Messages => Get<MessagesViewModel>();

    public ProjectTreeViewModel Tree => Get<ProjectTreeViewModel>();

    public TraceViewModel Trace => Get<TraceViewModel>();

    public RunViewModel Run => Get<RunViewModel>();

    public FloorViewModel Floor => Get<FloorViewModel>();

    public ShellViewModel Shell => Get<ShellViewModel>();

    public GuideViewModel Guide => Get<GuideViewModel>();

    public CustomersViewModel Customers => Get<CustomersViewModel>();

    public OutsideViewModel Outside => Get<OutsideViewModel>();

    public Scenario Scenario => Graph.Scenario!;

    /// <summary>Runs a test on Studio as it is after its start.</summary>
    public static Task EmptyAsync(Func<Desk, Task> test, string culture = "en-US") => WindowThread.RunAsync(async thread =>
    {
        await using var desk = new Desk(thread, culture);

        // All that looks at the project is there from the start, as in the window.
        _ = (desk.Graph, desk.Inspector, desk.Tree, desk.Trace, desk.Run, desk.Machine, desk.Messages, desk.Floor, desk.Shell, desk.Customers, desk.Outside);
        await test(desk);
    });

    /// <summary>Runs a test on the open sample.</summary>
    public static Task SampleAsync(Func<Desk, Task> test, string culture = "en-US") => EmptyAsync(
        desk =>
        {
            desk.Session.New(LotStartSample.Make(desk.Texts));
            return test(desk);
        },
        culture);

    /// <summary>Runs a test on the open sample, with runs in which happens what the test says.</summary>
    public static Task ScriptedAsync(Func<Desk, ScriptedRuns, Task> test) => WindowThread.RunAsync(async thread =>
    {
        var runs = new ScriptedRuns();
        await using var desk = new Desk(thread, "en-US", runs);
        runs.Project = () => desk.Project.Project!;
        _ = (desk.Graph, desk.Inspector, desk.Tree, desk.Trace, desk.Run, desk.Machine, desk.Messages, desk.Floor, desk.Shell, desk.Customers, desk.Outside);
        desk.Session.New(LotStartSample.Make(desk.Texts));
        await test(desk, runs);
    });

    /// <summary>Runs a test that waits for nothing on the open sample.</summary>
    public static Task SampleAsync(Action<Desk> test, string culture = "en-US") => SampleAsync(
        desk =>
        {
            test(desk);
            return Task.CompletedTask;
        },
        culture);

    /// <summary>Gives the menu of something on the canvas, or of the canvas itself.</summary>
    public IReadOnlyList<MenuEntry> On(object? about) => Get<CanvasMenu>().MenuAt(about, new CanvasPoint(200, 1500));

    /// <summary>Gives the menu of a row, or of the list itself.</summary>
    public IReadOnlyList<MenuEntry> Menu<T>(object? about)
        where T : IMenuSource => Get<T>().MenuFor(about);

    public T Get<T>()
        where T : notnull => _services.GetRequiredService<T>();

    public NodeType Type(string key) => Get<NodeCatalog>().Find(key)!;

    public NodeViewModel Node(string id) => Graph.Nodes.Single(node => node.Id.Value == id);

    /// <summary>Lets the window and what runs behind it go on, until something is so. No time passes.</summary>
    public static async Task UntilAsync(Func<bool> isSo)
    {
        var since = Stopwatch.GetTimestamp();

        for (var wait = default(SpinWait); !isSo();)
        {
            wait.SpinOnce(sleep1Threshold: -1);
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();

            if (Stopwatch.GetElapsedTime(since) > MostPatience)
            {
                ThreadPool.GetMaxThreads(out var most, out _);
                ThreadPool.GetAvailableThreads(out var free, out _);
                throw new TimeoutException($"Nothing came of it while the clock stood still. {most - free} threads are at work, and {ThreadPool.PendingWorkItemCount} things wait.");
            }

            await Task.Yield();
        }
    }

    /// <summary>Lets everything happen that can while the clock stands still.</summary>
    /// <remarks>
    /// Twice in a row, with what waits for the window in between: that may give the thread pool something to do again.
    /// The pool is the one of all tests that run at the same time, so this waits for a little more than it has to.
    /// </remarks>
    public static Task SettleAsync()
    {
        var quiet = 0;
        return UntilAsync(() => (quiet = IsAnybodyAtWork() ? 0 : quiet + 1) > 2);
    }

    /// <summary>Lets time pass, a hundredth of a second at a time, until something is so.</summary>
    /// <remarks>
    /// It goes on when nobody is at work, and never because a while is over. Ten of its seconds take a tenth of a real
    /// one, and a computer that holds one thread up for as long had the timers of the protocol run out.
    /// </remarks>
    public async Task PassAsync(Func<bool> isSo)
    {
        var since = Stopwatch.GetTimestamp();

        do
        {
            await SettleAsync();
            Time.Advance(TimeSpan.FromMilliseconds(10));

            // A test that is ended from outside says nothing about what it waited for.
            if (Stopwatch.GetElapsedTime(since) > MostPatience)
            {
                throw new TimeoutException($"Nothing came of it. {Run.Status} at {Run.Elapsed}, {Notice.Text} {Seen()}");
            }
        }
        while (!isSo());
    }

    /// <summary>Says what a line is at, lot by lot and machine by machine.</summary>
    private string Seen() => Get<RunFeed>().Run?.Line is not { } line ? string.Empty
        : $"{line.Count}; {string.Join("; ", line.Machines.Select(machine => $"{machine}"))}; {string.Join("; ", line.Lots.Where(lot => lot.State != LotState.Done).Take(20).Select(lot => $"{lot.Id} {lot.State} {lot.Visits.Count} {lot.Visits.LastOrDefault()?.Trouble}"))}";

    /// <summary>Lets time pass until the run is over and its last line is shown.</summary>
    public Task FinishAsync() => PassAsync(() => !Run.IsRunning);

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    /// <summary>Asks whether the thread pool has work. A thread that has begun with its own counts, also while the computer lets it wait.</summary>
    private static bool IsAnybodyAtWork()
    {
        ThreadPool.GetMaxThreads(out var most, out _);
        ThreadPool.GetAvailableThreads(out var free, out _);
        return free < most || ThreadPool.PendingWorkItemCount > 0;
    }
}

internal sealed class TestDialogs : IStudioDialogs
{
    public string? Open { get; set; }

    public string? Save { get; set; }

    public SaveAnswer Answer { get; set; } = SaveAnswer.Cancel;

    public bool Overwrite { get; set; }

    public string? Package { get; set; }

    public string? Export { get; set; }

    public bool GoOutside { get; set; }

    public List<string> Asked { get; } = [];

    public string? AskWhatToOpen() => Open;

    public string? AskWhereToSave(string name) => Save;

    public string? AskWhichPackage() => Package;

    public string? AskWhereToExport(string name, string? agent = null)
    {
        Asked.Add(agent is null ? name : $"{agent}: {name}");
        return Export;
    }

    public bool AskToGoOutside(string places)
    {
        Asked.Add(places);
        return GoOutside;
    }

    public SaveAnswer AskToSave(string project)
    {
        Asked.Add(project);
        return Answer;
    }

    public string? ArrangementName { get; set; }

    public string? AskWhatToCallArrangement(string name)
    {
        Asked.Add(name);
        return ArrangementName;
    }

    public bool AskToOverwrite(string files)
    {
        Asked.Add(files);
        return Overwrite;
    }

    public void Tell(string message) => Asked.Add(message);
}

internal sealed class TestAgents : IAgentHost
{
    public event EventHandler? Changed;

    public string PipeName => "test";

    public bool IsListening { get; private set; }

    public AgentAccess Access { get; set; } = AgentAccess.Edit;

    public List<string> Names { get; } = [];

    public List<AgentCall> Done { get; } = [];

    public IReadOnlyList<string> Agents => [.. Names];

    public IReadOnlyList<AgentCall> Calls => [.. Done];

    public void Start() => IsListening = true;

    public void Tell() => Changed?.Invoke(this, EventArgs.Empty);
}

internal sealed class TestHelp : IStudioHelp
{
    public int Logs { get; private set; }

    public string Version => "1.2.3";

    public List<(string Culture, string Page)> Pages { get; } = [];

    public void ShowLogs() => Logs++;

    /// <summary>Gets or sets a value indicating whether this computer has a program that shows a page.</summary>
    public bool HasBrowser { get; set; } = true;

    public bool ShowManual(string culture, string page)
    {
        Pages.Add((culture, page));
        return HasBrowser;
    }
}

internal sealed class TestClipboard : IStudioClipboard
{
    /// <summary>Gets or sets a value indicating whether another program holds it.</summary>
    public bool IsHeld { get; set; }

    public string? Text { get; private set; }

    public bool Put(string text)
    {
        Text = IsHeld ? Text : text;
        return !IsHeld;
    }
}

internal sealed class TestSettings : IStudioSettings
{
    public string? Culture { get; set; }

    public IReadOnlyList<string> Recent { get; set; } = [];

    public string? AgentAccess { get; set; }

    public string? TraceTime { get; set; }

    public string? Arrangement { get; set; }

    public string? OwnArrangements { get; set; }

    public bool AsksForVersions { get; set; } = true;

    public DateTimeOffset? VersionsAskedAt { get; set; }

    public string? NewestVersion { get; set; }
}

/// <summary>What is published, as a test says.</summary>
internal sealed class TestReleases : IStudioReleases
{
    public List<StudioRelease> All { get; } = [];

    public int Questions { get; private set; }

    /// <summary>Gets the files that somebody wanted.</summary>
    public List<ReleaseFile> Fetched { get; } = [];

    /// <summary>Gets or sets why there is no answer, or null.</summary>
    public ReleasesProblem? Problem { get; set; }

    /// <summary>Gets or sets what a file waits for that is on its way.</summary>
    public Task Arrival { get; set; } = Task.CompletedTask;

    public void Publish(string version, string notes = "", bool hasInstaller = true) => All.Insert(0, new StudioRelease(Version.Parse(version), $"Studio {version}", new DateTimeOffset(2027, 1, 15, 8, 0, 0, TimeSpan.Zero), notes, new Uri($"https://example.org/{version}"))
    {
        Installer = hasInstaller ? new ReleaseFile($"{version}.exe", new Uri($"https://example.org/{version}.exe"), 10, "ab") : null,
    });

    public async Task<IReadOnlyList<StudioRelease>> ListAsync(CancellationToken cancellationToken)
    {
        await Task.Yield();
        Questions++;
        return Problem is { } problem ? throw new ReleasesException(problem, "so") : [.. All];
    }

    public async Task<string> FetchAsync(ReleaseFile file, IProgress<double> progress, CancellationToken cancellationToken)
    {
        progress.Report(0.25);
        await Arrival.WaitAsync(cancellationToken);
        Fetched.Add(file);
        return Problem is { } problem ? throw new ReleasesException(problem, "so") : $"here/{file.Name}";
    }
}

/// <summary>Installs nothing, and says what it was told.</summary>
internal sealed class TestInstaller : IStudioInstaller
{
    public bool CanInstall { get; set; } = true;

    public List<(string Installer, string Sha256, string? Project)> Installed { get; } = [];

    public List<string> Pages { get; } = [];

    /// <summary>Gets or sets what the installer does, until it has ended.</summary>
    public Task Work { get; set; } = Task.CompletedTask;

    public Task InstallAsync(string installer, ReleaseFile file, string? project)
    {
        Installed.Add((installer, file.Sha256, project));
        return Work;
    }

    public void ShowPage(Uri page) => Pages.Add(page.AbsoluteUri);
}
