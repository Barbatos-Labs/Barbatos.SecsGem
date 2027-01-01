// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Guides;

/// <summary>The guide of the sample that is open: what to do now, and whether it is done.</summary>
/// <remarks>It never does anything in the project, and nobody has to follow it. It goes with the project that it is about.</remarks>
public sealed partial class GuideViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly RunFeed _feed;
    private readonly RunViewModel _run;
    private readonly TraceViewModel _trace;
    private readonly LotsViewModel _lots;
    private readonly ISelection _selection;
    private readonly StudioPages _pages;
    private readonly IStudioTexts _texts;
    private readonly HashSet<int> _done = [];
    private Guide? _guide;
    private Guid _project;
    private int _at;

    /// <summary>Makes it.</summary>
    public GuideViewModel(ProjectDesk desk, RunFeed feed, RunViewModel run, TraceViewModel trace, LotsViewModel lots, ISelection selection, StudioPages pages, IStudioTexts texts)
    {
        (_desk, _feed, _run, _trace, _lots, _selection, _pages, _texts) = (desk, feed, run, trace, lots, selection, pages, texts);
        _desk.Changed += OnSomethingDone;
        _run.PropertyChanged += OnRunChanged;
        _trace.PropertyChanged += OnTraceChanged;
        _lots.PropertyChanged += OnLotsChanged;
        _feed.Ticked += OnTicked;
        _texts.Changed += OnSomethingDone;
    }

    /// <summary>Gets a value indicating whether it is seen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReturn))]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets a value indicating whether the open project has a guide that somebody has put away.</summary>
    public bool CanReturn => IsOfThisProject && !IsOpen;

    /// <summary>Gets what the guide is called.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    /// <summary>Gets which step it is of how many.</summary>
    [ObservableProperty]
    public partial string Place { get; private set; } = string.Empty;

    /// <summary>Gets what the step is called.</summary>
    [ObservableProperty]
    public partial string Heading { get; private set; } = string.Empty;

    /// <summary>Gets what to do. What stands between two asterisks and two others is a word of the window.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether there is something to do here, and not only to read.</summary>
    [ObservableProperty]
    public partial bool HasTask { get; private set; }

    /// <summary>Gets a value indicating whether it is done.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; private set; }

    /// <summary>Gets a value indicating whether there is a place to show.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowCommand))]
    public partial bool HasPlace { get; private set; }

    /// <summary>Gets a value indicating whether this is the first step.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    public partial bool IsFirst { get; private set; } = true;

    /// <summary>Gets a value indicating whether this is the last step.</summary>
    [ObservableProperty]
    public partial bool IsLast { get; private set; }

    private bool CanGoBack => !IsFirst;

    private bool IsOfThisProject => _guide is not null && _desk.Project?.Id == _project;

    /// <summary>Begins a guide with the project that it is about.</summary>
    public void Begin(Guide guide, Guid project)
    {
        ArgumentNullException.ThrowIfNull(guide);
        (_guide, _project, _at) = (guide, project, 0);
        _done.Clear();
        _isPutAway = false;
        Look();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnSomethingDone;
        _run.PropertyChanged -= OnRunChanged;
        _trace.PropertyChanged -= OnTraceChanged;
        _lots.PropertyChanged -= OnLotsChanged;
        _feed.Ticked -= OnTicked;
        _texts.Changed -= OnSomethingDone;
    }

    private bool _isPutAway;

    /// <summary>Goes on, whether the step is done or not. After the last one the guide is put away.</summary>
    [RelayCommand]
    private void Next()
    {
        if (IsLast)
        {
            Close();
        }
        else
        {
            GoTo(_at + 1);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => GoTo(_at - 1);

    /// <summary>Puts the guide away. It can be had again for as long as its project is open.</summary>
    [RelayCommand]
    private void Close()
    {
        _isPutAway = true;
        Look();
    }

    /// <summary>Has the guide again, where it was.</summary>
    [RelayCommand]
    private void Return()
    {
        _isPutAway = false;
        Look();
    }

    /// <summary>Shows what the step is about.</summary>
    [RelayCommand(CanExecute = nameof(HasPlace))]
    private void Show()
    {
        var step = _guide!.Steps[_at];

        if (step.Page is { } page)
        {
            _pages.Show(page);
        }

        if (step.Shows is { } what)
        {
            _selection.Select(what);
        }
    }

    private void GoTo(int step)
    {
        _at = step;
        Look();
    }

    private void OnSomethingDone(object? sender, EventArgs e) => Look();

    private void OnRunChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RunViewModel.HasPassed) or nameof(RunViewModel.IsPaused))
        {
            Look();
        }
    }

    private void OnTraceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TraceViewModel.Selected) or nameof(TraceViewModel.OnlyLot))
        {
            Look();
        }
    }

    private void OnLotsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LotsViewModel.Selected) or nameof(LotsViewModel.Search))
        {
            Look();
        }
    }

    /// <summary>Nobody says that a line has come further, so it is asked for as long as a step waits for that.</summary>
    private void OnTicked(object? sender, EventArgs e)
    {
        if (IsOpen && HasTask && !IsDone && _feed.Run?.Line is not null)
        {
            Look();
        }
    }

    /// <summary>Says where the guide is. What was done once stays done, though it may have been taken back since.</summary>
    private void Look()
    {
        IsOpen = IsOfThisProject && !_isPutAway;
        OnPropertyChanged(nameof(CanReturn));

        if (!IsOfThisProject)
        {
            return;
        }

        var step = _guide!.Steps[_at];

        var facts = new GuideFacts(_desk.State!, _feed.Run, _run.HasPassed, _run.IsPaused, _trace.Selected?.Event)
        {
            Lot = _lots.Selected?.Info,
            LotOfTrace = _trace.OnlyLot,
            Sought = _lots.Search,
        };

        if (step.IsDone?.Invoke(facts) == true)
        {
            _done.Add(_at);
        }

        Title = _texts[$"guide.{_guide.Key}.title"];
        Place = _texts.Fill("guide.place", ("step", $"{_at + 1}"), ("steps", $"{_guide.Steps.Count}"));
        Heading = _texts[$"guide.{_guide.Key}.{step.Key}.title"];
        Text = _texts[$"guide.{_guide.Key}.{step.Key}.text"];
        (HasTask, IsDone) = (step.IsDone is not null, _done.Contains(_at));
        HasPlace = step.Page is not null || step.Shows is not null;
        (IsFirst, IsLast) = (_at == 0, _at == _guide.Steps.Count - 1);
    }
}
