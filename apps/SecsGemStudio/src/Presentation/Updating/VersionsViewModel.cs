// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Updating;

/// <summary>What Studio knows of its other versions.</summary>
public enum VersionsState
{
    /// <summary>Nothing yet: nobody has been asked.</summary>
    NotAsked,

    /// <summary>It is being asked.</summary>
    Asking,

    /// <summary>There is no network, or nobody at the other end.</summary>
    NotReached,

    /// <summary>GitHub does not want to answer now.</summary>
    Refused,

    /// <summary>There is no newer one.</summary>
    Newest,

    /// <summary>There is a newer one.</summary>
    Newer,

    /// <summary>The newer one is on its way here.</summary>
    Fetching,

    /// <summary>What came is not what was published.</summary>
    NotTheSame,

    /// <summary>The newer one is here and can be installed.</summary>
    Fetched,

    /// <summary>Its installer has begun, and closes this Studio.</summary>
    Installing,

    /// <summary>The installer has ended, and this Studio is still here.</summary>
    NotInstalled,
}

/// <summary>A version in the list.</summary>
/// <param name="Version">Which one.</param>
/// <param name="Date">When it was published, for the reader.</param>
/// <param name="Release">What is known of it, or null for one that is not published.</param>
/// <param name="IsThis">Whether it is the one that is running.</param>
/// <param name="IsNewer">Whether it is newer than that.</param>
public sealed record VersionLine(Version Version, string Date, StudioRelease? Release, bool IsThis, bool IsNewer)
{
    /// <summary>Gets what it is called.</summary>
    public string Name => $"v{Version}";
}

/// <summary>Which version this is, what is new in the others, and how somebody gets the newest.</summary>
/// <remarks>
/// It asks at most once a day by itself, says nothing where there is no network, and opens nothing: a mark beside the
/// version is all that somebody sees who does not ask. It can be told not to ask at all.
/// </remarks>
public sealed partial class VersionsViewModel : ObservableObject, IDisposable
{
    /// <summary>How long it leaves GitHub alone.</summary>
    public static readonly TimeSpan BetweenQuestions = TimeSpan.FromDays(1);

    // Studio is open for days in some places, so it looks at the clock now and then. At first the window is busy.
    private static readonly TimeSpan UntilTheFirst = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromHours(1);
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    private readonly IStudioReleases _releases;
    private readonly IStudioInstaller _installer;
    private readonly IStudioSettings _settings;
    private readonly IStudioTexts _texts;
    private readonly IProjectSession _session;
    private readonly ShellViewModel _shell;
    private readonly IUiThread _ui;
    private readonly TimeProvider _time;
    private ITimer? _clock;
    private CancellationTokenSource? _stop;
    private IReadOnlyList<StudioRelease> _known = [];
    private DateTimeOffset? _listedAt;

    /// <summary>Makes it.</summary>
    public VersionsViewModel(IStudioReleases releases, IStudioInstaller installer, IStudioHelp help, IStudioSettings settings, IStudioTexts texts, IProjectSession session, ShellViewModel shell, IUiThread ui, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(help);
        (_releases, _installer, _settings, _texts, _session, _shell, _ui, _time) = (releases, installer, settings, texts, session, shell, ui, time);
        Current = Version.TryParse(help.Version.Split('-')[0], out var version) ? version : new Version(0, 0, 0);
        Newer = Version.TryParse(settings.NewestVersion, out var newest) && newest > Current ? newest : null;
        List();
        texts.Changed += OnLanguageChanged;
    }

    /// <summary>Gets the version that is running.</summary>
    public Version Current { get; }

    /// <summary>Gets how somebody would name it.</summary>
    public string Name => $"v{Current}";

    /// <summary>Gets a value indicating whether the list is to be seen.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets the newest version if it is newer than this one, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewer), nameof(UpdateText), nameof(Tip))]
    public partial Version? Newer { get; private set; }

    /// <summary>Gets a value indicating whether there is a newer version.</summary>
    public bool HasNewer => Newer is not null;

    /// <summary>Gets the versions, the newest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<VersionLine> All { get; private set; } = [];

    /// <summary>Gets or sets the version whose notes are read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Notes), nameof(Title), nameof(IsWithoutNotes))]
    [NotifyCanExecuteChangedFor(nameof(ShowPageCommand))]
    public partial VersionLine? Selected { get; set; }

    /// <summary>Gets what is new in it.</summary>
    public ValueList<NoteBlock> Notes => ReleaseNotes.Read(Selected?.Release?.Notes, _texts.Culture);

    /// <summary>Gets a value indicating whether nobody has written what is new in it.</summary>
    public bool IsWithoutNotes => Notes.Count == 0;

    /// <summary>Gets what the version is called whose notes are read.</summary>
    public string Title => Selected?.Release?.Title ?? (Selected is { } line ? $"SecsGemStudio {line.Version}" : string.Empty);

    /// <summary>Gets what is known, or what goes on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText), nameof(IsFetching), nameof(CanUpdate), nameof(IsTrouble))]
    [NotifyCanExecuteChangedFor(nameof(AskCommand), nameof(UpdateCommand), nameof(StopCommand))]
    public partial VersionsState State { get; private set; }

    /// <summary>Gets the same for the reader.</summary>
    public string StateText => _texts.Fill(
        $"versions.state.{State}",
        ("version", $"{Newer ?? Current}"),
        ("percent", Fetched.ToString("P0", _texts.Culture)));

    /// <summary>Gets a value indicating whether something did not go as it should.</summary>
    public bool IsTrouble => State is VersionsState.NotReached or VersionsState.Refused or VersionsState.NotTheSame or VersionsState.NotInstalled;

    /// <summary>Gets how much of the newer version is here, from 0 to 1.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    public partial double Fetched { get; private set; }

    /// <summary>Gets a value indicating whether the newer version is on its way.</summary>
    public bool IsFetching => State == VersionsState.Fetching;

    /// <summary>Gets a value indicating whether somebody can have the newer version now.</summary>
    public bool CanUpdate => HasNewer && _known.Count > 0 && State is not (VersionsState.Asking or VersionsState.Fetching or VersionsState.Installing);

    /// <summary>Gets what the button says that gets it: where it cannot be installed from here, there is a page for it.</summary>
    public string UpdateText => InstallerOfNewer is null ? _texts["versions.page"] : _texts.Fill("versions.update", ("version", $"{Newer}"));

    /// <summary>Gets what somebody is told who points at the version.</summary>
    public string Tip => Newer is { } newer ? _texts.Fill("versions.tip-newer", ("version", $"{newer}")) : _texts["versions.tip"];

    /// <summary>Gets or sets a value indicating whether it asks by itself, once a day.</summary>
    public bool AsksByItself
    {
        get => _settings.AsksForVersions;
        set
        {
            _settings.AsksForVersions = value;
            OnPropertyChanged();
        }
    }

    private ReleaseFile? InstallerOfNewer => _installer.CanInstall ? _known.FirstOrDefault(release => release.Version == Newer)?.Installer : null;

    /// <summary>Begins to ask now and then. Without this it asks only when somebody wants to know.</summary>
    public void Start() => _clock ??= _time.CreateTimer(_ => _ = _ui.InvokeAsync(() => _ = LookAtTheClockAsync()), null, UntilTheFirst, BetweenLooks);

    /// <inheritdoc/>
    public void Dispose()
    {
        _texts.Changed -= OnLanguageChanged;
        _clock?.Dispose();
        _stop?.Cancel();
    }

    /// <summary>Shows the versions, and asks for them unless that was a moment ago.</summary>
    [RelayCommand]
    private async Task OpenAsync()
    {
        IsOpen = true;

        if (AskCommand.CanExecute(null) && (_listedAt is not { } at || _time.GetUtcNow() - at > Fresh))
        {
            await AskAsync();
        }
    }

    /// <summary>Puts them away. What is on its way goes on coming.</summary>
    [RelayCommand]
    private void Close() => IsOpen = false;

    private bool CanAsk() => State is not (VersionsState.Asking or VersionsState.Fetching or VersionsState.Installing);

    /// <summary>Asks which versions there are.</summary>
    [RelayCommand(CanExecute = nameof(CanAsk))]
    private async Task AskAsync()
    {
        State = VersionsState.Asking;

        try
        {
            _known = await _releases.ListAsync(CancellationToken.None);
            _listedAt = _settings.VersionsAskedAt = _time.GetUtcNow();
            Newer = _known.Count > 0 && _known[0].Version > Current ? _known[0].Version : null;
            _settings.NewestVersion = Newer?.ToString();
            List();
            State = HasNewer ? VersionsState.Newer : VersionsState.Newest;
        }
        catch (ReleasesException exception)
        {
            // Where nobody was reached nobody was asked, and the next look at the clock may try again.
            if (exception.Problem != ReleasesProblem.NotReached)
            {
                _settings.VersionsAskedAt = _time.GetUtcNow();
            }

            State = exception.Problem == ReleasesProblem.NotReached ? VersionsState.NotReached : VersionsState.Refused;
        }
    }

    /// <summary>Fetches the newer version and installs it, or shows where it is.</summary>
    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private async Task UpdateAsync()
    {
        if (InstallerOfNewer is not { } file)
        {
            if (_known.FirstOrDefault(release => release.Version == Newer) is { } release)
            {
                _installer.ShowPage(release.Page);
            }

            return;
        }

        try
        {
            using var stop = _stop = new CancellationTokenSource();
            (Fetched, State) = (0, VersionsState.Fetching);
            var path = await _releases.FetchAsync(file, new Told(share => _ = _ui.InvokeAsync(() => Fetched = share)), stop.Token);
            _stop = null;

            // Whoever has gone on with something else in the meantime is not to be asked in the middle of it.
            if (!IsOpen || !await _shell.CanLeaveAsync())
            {
                State = VersionsState.Fetched;
                return;
            }

            State = VersionsState.Installing;
            await _installer.InstallAsync(path, file, _session.Current?.Location);
            State = VersionsState.NotInstalled;
        }
        catch (OperationCanceledException)
        {
            State = VersionsState.Newer;
        }
        catch (ReleasesException exception)
        {
            State = exception.Problem switch
            {
                ReleasesProblem.NotReached => VersionsState.NotReached,
                ReleasesProblem.NotTheSame => VersionsState.NotTheSame,
                _ => VersionsState.Refused,
            };
        }
        finally
        {
            _stop = null;
        }
    }

    /// <summary>Stops what is on its way here.</summary>
    [RelayCommand(CanExecute = nameof(IsFetching))]
    private void Stop() => _stop?.Cancel();

    private bool CanShowPage() => Selected?.Release is not null;

    /// <summary>Shows the version that is read on its page.</summary>
    [RelayCommand(CanExecute = nameof(CanShowPage))]
    private void ShowPage() => _installer.ShowPage(Selected!.Release!.Page);

    /// <summary>Follows a link in the notes.</summary>
    [RelayCommand]
    private void Follow(Uri? link)
    {
        if (link is not null)
        {
            _installer.ShowPage(link);
        }
    }

    private async Task LookAtTheClockAsync()
    {
        var now = _time.GetUtcNow();

        // A clock that was put back would keep it quiet for as long as it was wrong.
        if (_settings.AsksForVersions && CanAsk() && (_settings.VersionsAskedAt is not { } at || at > now || now - at >= BetweenQuestions))
        {
            var before = State;
            await AskAsync();

            // Nobody has asked, so nobody has to know that there was no answer.
            if (IsTrouble)
            {
                State = before;
            }
        }
    }

    private void List()
    {
        var read = Selected?.Version;
        var lines = _known.Select(release => new VersionLine(release.Version, DateOf(release), release, release.Version == Current, release.Version > Current)).ToList();

        // One that somebody has built is in no list. It is still the one that they have.
        if (!lines.Exists(line => line.IsThis))
        {
            lines.Add(new VersionLine(Current, string.Empty, null, IsThis: true, IsNewer: false));
        }

        All = [.. lines.OrderByDescending(line => line.Version)];
        Selected = All.FirstOrDefault(line => line.Version == read && !line.IsThis) ?? All[0];
        OnPropertyChanged(nameof(UpdateText));
        OnPropertyChanged(nameof(CanUpdate));
        UpdateCommand.NotifyCanExecuteChanged();

        string DateOf(StudioRelease release) => TimeZoneInfo.ConvertTime(release.Published, _time.LocalTimeZone).ToString("d", _texts.Culture);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        List();

        foreach (var name in (string[])[nameof(StateText), nameof(Tip), nameof(Notes), nameof(IsWithoutNotes)])
        {
            OnPropertyChanged(name);
        }
    }

    // The one of .NET tells it to the thread on which it was made, and not to one that somebody names.
    private sealed class Told(Action<double> tell) : IProgress<double>
    {
        public void Report(double value) => tell(value);
    }
}
