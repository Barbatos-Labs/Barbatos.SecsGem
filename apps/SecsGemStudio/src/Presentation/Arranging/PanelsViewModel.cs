// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Presentation.Guides;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>Which panels are open, where they are, and where they were when Studio was closed.</summary>
/// <remarks>It belongs to the person and not to the project: whoever opens the same project on another screen has a place for it of their own.</remarks>
public sealed partial class PanelsViewModel : ObservableObject, IDisposable
{
    private readonly IStudioSettings _settings;
    private readonly IStudioDialogs _dialogs;
    private readonly GuideViewModel _guide;
    private readonly ShellViewModel _shell;
    private readonly StudioPages _pages;
    private readonly IStudioTexts _texts;
    private IPanels? _panels;
    private Arrangement? _kept;
    private bool _isArranged;

    /// <summary>Makes it.</summary>
    public PanelsViewModel(IStudioSettings settings, IStudioDialogs dialogs, GuideViewModel guide, ShellViewModel shell, StudioPages pages, IStudioTexts texts)
    {
        (_settings, _dialogs, _guide, _shell, _pages, _texts) = (settings, dialogs, guide, shell, pages, texts);
        Own = ArrangementText.ReadOwn(settings.OwnArrangements);
        _guide.PropertyChanged += OnGuideChanged;
        _shell.PropertyChanged += OnShellChanged;
        _pages.Wanted += OnPageWanted;
    }

    /// <summary>Gets a value indicating whether the panels are seen. Without a project there is nothing in them.</summary>
    public bool IsUsed => _isArranged && _shell.HasProject;

    /// <summary>Gets the arrangements that somebody has kept, in the order in which they did.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnArrangement> Own { get; private set; }

    /// <summary>Takes over the panels of the window, and puts them where they were as soon as there is a project.</summary>
    /// <returns>Where the window was, or null if it was never closed.</returns>
    /// <remarks>Without a project there is nothing in them, and one with a window of its own would be there alone.</remarks>
    public WindowPlace? Begin(IPanels panels)
    {
        ArgumentNullException.ThrowIfNull(panels);
        _panels?.Closed -= OnClosed;
        (_panels, _isArranged) = (panels, false);
        _panels.Closed += OnClosed;
        _kept = ArrangementText.Read(_settings.Arrangement);
        BeginWithProject();
        return _kept?.Window;
    }

    /// <summary>Keeps where they are, for the next time.</summary>
    /// <param name="window">Where the window is.</param>
    public void End(WindowPlace window)
    {
        var where = _isArranged ? _panels!.Read().Mend() : _kept ?? StandardArrangements.Default;
        _settings.Arrangement = ArrangementText.Write(where with { Window = window });
    }

    /// <summary>Gets where a panel is.</summary>
    public PanelState StateOf(StudioPage page) => _isArranged ? _panels!.StateOf(page) : PanelState.Closed;

    /// <summary>Says whether only the name of a panel can be left. Where the work is that cannot be done.</summary>
    public bool CanTuck(StudioPage page) => _isArranged && _panels!.CanTuck(page);

    /// <summary>Says whether somebody can open or close a panel now. There is a guide only for a sample.</summary>
    public bool CanToggle(StudioPage page) => IsUsed && (page != StudioPage.Guide || _guide.IsOpen || _guide.CanReturn);

    /// <summary>Opens a panel that is closed, and closes one that is open.</summary>
    public void Toggle(StudioPage page)
    {
        if (StateOf(page) == PanelState.Closed)
        {
            _pages.Show(page);
        }
        else
        {
            Close(page);
        }
    }

    /// <summary>Closes a panel.</summary>
    public void Close(StudioPage page)
    {
        _panels?.Close(page);
        OnClosed(this, new PageWantedEventArgs(page));
    }

    /// <summary>Gives a panel a window of its own.</summary>
    public void Float(StudioPage page) => _panels?.Float(page);

    /// <summary>Puts a panel back into the window.</summary>
    public void Dock(StudioPage page) => _panels?.Dock(page);

    /// <summary>Leaves only the name of a panel.</summary>
    public void Tuck(StudioPage page) => _panels?.Tuck(page);

    /// <summary>Puts all panels somewhere.</summary>
    public void Arrange(Arrangement arrangement)
    {
        _panels?.Arrange(arrangement.Mend());
        _isArranged = _panels is not null;
        FollowGuide();
    }

    /// <summary>Puts all panels where Studio has them at first.</summary>
    [RelayCommand]
    private void Reset() => Arrange(StandardArrangements.Default);

    /// <summary>Keeps where the panels are now under a name that somebody gives.</summary>
    [RelayCommand]
    private void Keep()
    {
        var number = Own.Count + 1;

        while (Own.Any(own => own.Name == NameOf(number)))
        {
            number++;
        }

        if (_isArranged && _dialogs.AskWhatToCallArrangement(NameOf(number))?.Trim() is { Length: > 0 } name)
        {
            var kept = new OwnArrangement(name, _panels!.Read().Mend());

            // The one of that name is where it was in the list, with the panels where they are now.
            Remember(Own.Any(own => own.Name == name) ? [.. Own.Select(own => own.Name == name ? kept : own)] : [.. Own, kept]);
        }

        string NameOf(int number) => _texts.Fill("view.own-name", ("number", $"{number}"));
    }

    /// <summary>Forgets an arrangement that somebody has kept. The panels stay where they are.</summary>
    [RelayCommand]
    private void Forget(OwnArrangement? own) => Remember([.. Own.Where(other => other != own)]);

    /// <inheritdoc/>
    public void Dispose()
    {
        _guide.PropertyChanged -= OnGuideChanged;
        _shell.PropertyChanged -= OnShellChanged;
        _pages.Wanted -= OnPageWanted;
        _panels?.Closed -= OnClosed;
    }

    private void Remember(IReadOnlyList<OwnArrangement> own)
    {
        Own = own;
        _settings.OwnArrangements = own.Count == 0 ? null : ArrangementText.WriteOwn(own);
    }

    /// <summary>Shows a page that a guide, a menu or the finder points to, also if somebody has closed it.</summary>
    private void OnPageWanted(object? sender, PageWantedEventArgs e)
    {
        if (!_isArranged)
        {
            return;
        }

        if (e.Page != StudioPage.Guide || _guide.IsOpen)
        {
            _panels!.Show(e.Page);
        }
        else if (_guide.CanReturn)
        {
            _guide.ReturnCommand.Execute(null);
        }
    }

    /// <summary>A guide whose panel is closed is put away. It would go on unseen, and nobody could have it again.</summary>
    private void OnClosed(object? sender, PageWantedEventArgs e)
    {
        if (e.Page == StudioPage.Guide && _guide.IsOpen)
        {
            _guide.CloseCommand.Execute(null);
        }
    }

    private void OnGuideChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GuideViewModel.IsOpen))
        {
            FollowGuide();
        }
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.HasProject))
        {
            BeginWithProject();
            OnPropertyChanged(nameof(IsUsed));
        }
    }

    private void BeginWithProject()
    {
        if (_panels is not null && !_isArranged && _shell.HasProject)
        {
            Arrange(_kept ?? StandardArrangements.Default);
        }
    }

    /// <summary>The panel of the guide is there while there is a guide.</summary>
    private void FollowGuide()
    {
        if (!_isArranged)
        {
            return;
        }

        if (_guide.IsOpen)
        {
            _panels!.Show(StudioPage.Guide);
        }
        else
        {
            _panels!.Close(StudioPage.Guide);
        }
    }
}
