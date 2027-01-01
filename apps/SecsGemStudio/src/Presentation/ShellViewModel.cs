// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>A language that somebody can choose, by the name it has for itself.</summary>
public sealed record LanguageChoice(CultureInfo Culture)
{
    /// <summary>Gets its name, such as "Tiếng Việt".</summary>
    public string Name { get; } = Capital((Culture.IsNeutralCulture ? Culture : Culture.Parent).NativeName);

    /// <inheritdoc/>
    public override string ToString() => Name;

    private static string Capital(string name) => string.Concat(name[..1].ToUpperInvariant(), name.AsSpan(1));
}

/// <summary>The window: which project is open, its steps back and forth, and the language.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private const int MostRecent = 8;

    private readonly IProjectSession _session;
    private readonly ProjectDesk _desk;
    private readonly IStudioTexts _texts;
    private readonly IStudioDialogs _dialogs;
    private readonly IStudioSettings _settings;
    private readonly IProjectPackages _packages;
    private readonly GuideViewModel _guide;

    /// <summary>Makes it.</summary>
    public ShellViewModel(IProjectSession session, ProjectDesk desk, IStudioTexts texts, IStudioDialogs dialogs, IStudioSettings settings, IProjectPackages packages, GuideViewModel guide, Notice notice)
    {
        (_session, _desk, _texts, _dialogs, _settings, _packages, _guide, Notice) = (session, desk, texts, dialogs, settings, packages, guide, notice);
        Languages = [.. texts.Cultures.Select(culture => new LanguageChoice(culture))];
        Language = Languages.FirstOrDefault(choice => choice.Culture.Name == texts.Culture.Name);
        _desk.Changed += OnDeskChanged;
        _texts.Changed += OnLanguageChanged;
        FillRecent();
        Refresh();
    }

    /// <summary>Gets the line that says why something was not done.</summary>
    public Notice Notice { get; }

    /// <summary>Gets the languages.</summary>
    public IReadOnlyList<LanguageChoice> Languages { get; }

    /// <summary>Gets or sets the language.</summary>
    [ObservableProperty]
    public partial LanguageChoice? Language { get; set; }

    /// <summary>Gets the samples, in the order in which somebody learns from them.</summary>
    public IReadOnlyList<StudioSample> Samples => StudioSamples.All;

    /// <summary>Gets those of them that are short lessons.</summary>
    public IReadOnlyList<StudioSample> Lessons => StudioSamples.Lessons;

    /// <summary>Gets those of them that are factories.</summary>
    public IReadOnlyList<StudioSample> Factories => StudioSamples.Factories;

    /// <summary>Gets the projects that were open last.</summary>
    public ObservableCollection<string> Recent { get; } = [];

    /// <summary>Gets what the window is called.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "SecsGemStudio";

    /// <summary>Gets a value indicating whether a project is open.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(SaveAsCommand))]
    public partial bool HasProject { get; private set; }

    /// <summary>Gets a value indicating whether there is something that is not saved.</summary>
    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

    /// <summary>Gets a value indicating whether there is something to take back.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool CanUndo { get; private set; }

    /// <summary>Gets a value indicating whether there is something to do again.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    public partial bool CanRedo { get; private set; }

    /// <summary>Gets what would be taken back.</summary>
    [ObservableProperty]
    public partial string UndoText { get; private set; } = string.Empty;

    /// <summary>Gets what would be done again.</summary>
    [ObservableProperty]
    public partial string RedoText { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether a file is being read or written.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    /// <summary>Gets a value indicating whether work would be gone if Studio ended now.</summary>
    /// <remarks>A sample, a new project or a package in which nobody has changed anything can go: it can be had again.</remarks>
    public bool HasSomethingToLose => _session.Current is { IsDirty: true } state && state is not { Location: null, Undo.Count: 0 };

    /// <summary>Asks what becomes of what is not saved.</summary>
    /// <returns>Whether the project can go.</returns>
    public async Task<bool> CanLeaveAsync() => !HasSomethingToLose
        || _session.Current is not { } state
        || _dialogs.AskToSave(state.Project.Name) switch
        {
            SaveAnswer.Save => await WriteAsync(state.Location),
            SaveAnswer.Discard => true,
            _ => false,
        };

    /// <summary>Says whether something in a folder is a project, or a package with one in it.</summary>
    /// <param name="path">Where it is.</param>
    public static bool IsProject(string path)
        => string.Equals(Path.GetExtension(path), IProjectPackages.Extension, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetFileName(path), IProjectStore.FileName, StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.Combine(path, IProjectStore.FileName));

    /// <summary>Opens what somebody has double-clicked, or named when they started Studio.</summary>
    /// <param name="path">A package, the folder of a project, or the file in it that makes it one.</param>
    public async Task OpenAtAsync(string path)
    {
        if (!await CanLeaveAsync())
        {
            return;
        }

        if (string.Equals(Path.GetExtension(path), IProjectPackages.Extension, StringComparison.OrdinalIgnoreCase))
        {
            await ReadAsync(path, () => OpenPackageAsync(path));
            return;
        }

        // Remembered as it is, so it has to be good for a later day, when Studio is started from somewhere else.
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var location = string.Equals(Path.GetFileName(full), IProjectStore.FileName, StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(full)! : full;
        await ReadAsync(location, () => OpenFolderAsync(location));
    }

    /// <summary>Opens a sample with its guide, the first one if nobody says which. Nobody has to save it.</summary>
    [RelayCommand]
    private async Task OpenSampleAsync(StudioSample? sample)
    {
        if (await CanLeaveAsync())
        {
            sample ??= Samples[0];
            _guide.Begin(sample.Guide, _session.New(sample.Make(_texts)).Project.Id);
        }
    }

    /// <summary>Begins a project with a host, a scenario, and room for the rest.</summary>
    [RelayCommand]
    private async Task NewAsync()
    {
        if (await CanLeaveAsync())
        {
            _session.New(new SimulationProject
            {
                Id = Guid.NewGuid(),
                Name = _texts["project.new-name"],
                Endpoints = [new Endpoint { Id = new Id<Endpoint>("mes"), Name = "MES", Role = EndpointRole.Host, Placement = new Placement(-6, 0) }],
                Scenarios =
                [
                    new Scenario
                    {
                        Id = new Id<Scenario>("scenario"),
                        Name = _texts.Fill("project.new-scenario", ("number", "1")),
                        Nodes = [new Node { Id = new Id<Node>("start"), Type = "flow.start" }],
                    },
                ],
            });
        }
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (await CanLeaveAsync() && _dialogs.AskWhatToOpen() is { } location)
        {
            await ReadAsync(location, () => OpenFolderAsync(location));
        }
    }

    [RelayCommand]
    private async Task OpenRecentAsync(string? location)
    {
        if (location is not null && await CanLeaveAsync())
        {
            await ReadAsync(location, () => OpenFolderAsync(location));
        }
    }

    /// <summary>Opens what somebody else has exported. It is a project of its own from then on, and saved nowhere yet.</summary>
    [RelayCommand]
    private async Task OpenPackageAsync()
    {
        if (await CanLeaveAsync() && _dialogs.AskWhichPackage() is { } file)
        {
            await ReadAsync(file, () => OpenPackageAsync(file));
        }
    }

    [RelayCommand(CanExecute = nameof(HasProject))]
    private Task SaveAsync() => WriteAsync(_session.Current?.Location);

    [RelayCommand(CanExecute = nameof(HasProject))]
    private Task SaveAsAsync() => WriteAsync(null);

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _desk.Undo();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _desk.Redo();

    partial void OnLanguageChanged(LanguageChoice? value)
    {
        if (value is not null && value.Culture.Name != _texts.Culture.Name)
        {
            _settings.Culture = value.Culture.Name;
            _texts.Culture = value.Culture;
        }
    }

    private async Task OpenPackageAsync(string file) => _session.New(await _packages.ReadAsync(file));

    private async Task OpenFolderAsync(string location)
    {
        await _session.OpenAsync(location);
        Remember(location);
    }

    private async Task ReadAsync(string location, Func<Task> read)
    {
        IsBusy = true;

        try
        {
            await read();
        }
        catch (Exception exception) when (exception is ProjectFormatException or IOException or UnauthorizedAccessException)
        {
            _dialogs.Tell(_texts.Fill("project.cannot-open", ("location", location), ("reason", exception.Message)));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<bool> WriteAsync(string? location)
    {
        if (_session.Current is not { } state || (location ?? _dialogs.AskWhereToSave(state.Project.Name)) is not { } target)
        {
            return false;
        }

        IsBusy = true;

        try
        {
            try
            {
                await _session.SaveAsync(target);
            }
            catch (ProjectConflictException conflict)
            {
                if (!_dialogs.AskToOverwrite(string.Join('\n', conflict.Files)))
                {
                    return false;
                }

                await _session.SaveAsync(target, overwrite: true);
            }

            Remember(target);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _dialogs.Tell(_texts.Fill("project.cannot-save", ("location", target), ("reason", exception.Message)));
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Remember(string location)
    {
        _settings.Recent = [.. _settings.Recent.Where(other => other != location).Prepend(location).Take(MostRecent)];
        FillRecent();
    }

    private void FillRecent()
    {
        Recent.Clear();

        foreach (var location in _settings.Recent)
        {
            Recent.Add(location);
        }
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Language = Languages.FirstOrDefault(choice => choice.Culture.Name == _texts.Culture.Name);
        Refresh();
    }

    private void Refresh()
    {
        var state = _desk.State;
        HasProject = state is not null;
        IsDirty = state?.IsDirty == true;
        Title = state is null ? "SecsGemStudio" : $"{state.Project.Name}{(IsDirty ? " *" : "")} – SecsGemStudio";
        (CanUndo, CanRedo) = (state?.Undo.Count > 0, state?.Redo.Count > 0);
        UndoText = _texts.Fill("shell.undo", ("what", LabelOf(state?.Undo)));
        RedoText = _texts.Fill("shell.redo", ("what", LabelOf(state?.Redo)));
    }

    /// <summary>What somebody did has a key. What an agent did has the words of the agent, and its name.</summary>
    private string LabelOf(IReadOnlyList<HistoryEntry>? steps)
        => steps is not [{ Label: { } label } step, ..] ? string.Empty : step.Origin.IsAgent ? $"{step.Origin.Name}: {label}" : _texts.Find(label) ?? label;
}
