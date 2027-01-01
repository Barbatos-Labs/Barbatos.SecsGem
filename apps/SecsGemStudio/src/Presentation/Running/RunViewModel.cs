// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Running;

/// <summary>A speed that somebody can choose.</summary>
public sealed record SpeedChoice(double Speed)
{
    /// <summary>Gets what it says.</summary>
    public string Text => $"{Speed.ToString(CultureInfo.InvariantCulture)}×";

    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>Run, pause, step and stop.</summary>
public sealed partial class RunViewModel : ObservableObject, IDisposable
{
    private const int SecondsToSeeALotComeIn = 5;
    private const string NoTime = "00:00.0";

    private readonly ProjectDesk _desk;
    private readonly IRunControl _runs;
    private readonly RunFeed _feed;
    private readonly ScenarioGraphViewModel _graph;
    private readonly Notice _notice;
    private readonly IStudioTexts _texts;
    private readonly IUiThread _ui;
    private readonly TimeProvider _time;

    // A step of a scenario is read while it runs, and a shift is not waited for. Each has a speed of its own.
    private readonly SpeedChoice[] _speeds;
    private ISimulationRun? _run;
    private RunResult? _result;
    private Guid? _project;

    /// <summary>Makes it.</summary>
    public RunViewModel(ProjectDesk desk, IRunControl runs, RunFeed feed, ScenarioGraphViewModel graph, Notice notice, IStudioTexts texts, IUiThread ui, TimeProvider time)
    {
        (_desk, _runs, _feed, _graph, _notice, _texts, _ui, _time) = (desk, runs, feed, graph, notice, texts, ui, time);
        _speeds = [Speeds.First(choice => choice.Speed == 1), Speeds.First(choice => choice.Speed == 10)];
        Speed = _speeds[0];

        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _feed.Ticked += OnTicked;
        _feed.StateChanged += OnRunStateChanged;
        _graph.PropertyChanged += OnGraphChanged;
        _desk.Changed += OnDeskChanged;
        _texts.Changed += OnLanguageChanged;
    }

    /// <summary>Gets the speeds to choose from.</summary>
    public IReadOnlyList<SpeedChoice> Speeds { get; } = [.. new[] { 0.1, 0.25, 0.5, 1, 2, 5, 10, 20, 50, 100, 200, 500, RunRequest.FastestSpeed }.Select(speed => new SpeedChoice(speed))];

    /// <summary>Gets or sets the speed. A run that goes on goes on with it.</summary>
    [ObservableProperty]
    public partial SpeedChoice Speed { get; set; }

    /// <summary>Gets a value indicating whether the project makes something, so that there is a line to run.</summary>
    [ObservableProperty]
    public partial bool HasLine { get; private set; }

    /// <summary>Gets or sets a value indicating whether it is the line that runs, and not the scenario that is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunsScenario))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StepCommand))]
    public partial bool RunsLine { get; set; }

    /// <summary>Gets or sets a value indicating whether it is the scenario that is shown that runs, and not the line.</summary>
    public bool RunsScenario
    {
        get => !RunsLine;
        set => RunsLine = !value;
    }

    /// <summary>Gets a value indicating whether what would run does so as fast as time does, whatever is chosen: somebody outside has a part in it.</summary>
    [ObservableProperty]
    public partial bool IsInRealTime { get; private set; }

    /// <summary>Gets a value indicating whether a run goes on, paused or not.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(PauseCommand), nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets a value indicating whether it is paused.</summary>
    [ObservableProperty]
    public partial bool IsPaused { get; private set; }

    /// <summary>Gets how long it has run, on its own clock.</summary>
    [ObservableProperty]
    public partial string Elapsed { get; private set; } = NoTime;

    /// <summary>Gets a value indicating whether the clock of the run says something else than the one on the wall, with which it began.</summary>
    [ObservableProperty]
    public partial bool IsClockItsOwn { get; private set; }

    /// <summary>Gets what came of the last run, or how this one is.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether the last run passed: null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial bool? HasPassed { get; private set; }

    private bool CanStart => !IsRunning && CanStep;

    private bool CanStep => RunsLine || _graph.HasScenario;

    /// <inheritdoc/>
    public void Dispose()
    {
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _feed.Ticked -= OnTicked;
        _feed.StateChanged -= OnRunStateChanged;
        _graph.PropertyChanged -= OnGraphChanged;
        _desk.Changed -= OnDeskChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start() => Begin(isPaused: false);

    /// <summary>Stops the clock, or lets it go on.</summary>
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Pause()
    {
        if (_run is { State: RunState.Paused } paused)
        {
            paused.Resume();
        }
        else
        {
            _run?.Pause();
        }

        ShowState();
    }

    /// <summary>Lets one step run, and begins with the first if nothing runs.</summary>
    [RelayCommand(CanExecute = nameof(CanStep))]
    private void Step()
    {
        if (_runs.Current is not { State: not RunState.Ended } run)
        {
            run = Begin(isPaused: true);
        }
        else if (run.State == RunState.Running)
        {
            run.Pause();
        }

        run?.Step();
        ShowState();
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => _run?.Stop();

    /// <summary>Runs until the step that is selected is about to begin, or lets the run that there is go on until then.</summary>
    [RelayCommand]
    private void RunToHere()
    {
        if (_graph.Scenario is not { } scenario || _graph.Nodes.Where(node => node.IsSelected).Take(2).ToList() is not [{ IsOnAWay: true } step])
        {
            return;
        }

        var until = new NodeRef(scenario.Id, step.Id);

        if (_runs.Current is { State: not RunState.Ended } run)
        {
            run.Resume(until);
            ShowState();
        }
        else
        {
            // A scenario that no machine of the line goes through would never be come to there.
            Begin(isPaused: false, until, isAlone: _desk.Project?.ScenariosOfLine().Any(ran => ran.Id == scenario.Id) != true);
        }
    }

    private ISimulationRun? Begin(bool isPaused, NodeRef? until = null, bool isAlone = false)
    {
        var isLine = RunsLine && !isAlone;

        if (!isLine && _graph.Scenario is null)
        {
            return null;
        }

        var start = _runs.Start(isLine ? null : _graph.Scenario?.Id, IsInRealTime ? 1 : Speed.Speed, isPaused, _desk.Customer?.Id, until);

        if (start.IsStarted)
        {
            _notice.Clear();
        }
        else
        {
            _notice.Say("run.refused", ("reason", _texts.Of(start.Refusals[0])), ("count", $"{start.Refusals.Count}"));
        }

        return start.Run;
    }

    partial void OnRunsLineChanged(bool value)
    {
        Speed = _speeds[value ? 1 : 0];
        LookOutside();
    }

    partial void OnSpeedChanged(SpeedChoice value)
    {
        _speeds[RunsLine ? 1 : 0] = value;

        if (_run is { State: not RunState.Ended, Request.LeavesStudio: false } run)
        {
            run.Speed = value.Speed;
        }
    }

    private void OnRunStarted(object? sender, EventArgs e)
    {
        (_run, _result) = (_feed.Run, null);
        HasPassed = null;
        ShowState();
    }

    private void OnTicked(object? sender, EventArgs e) => ShowTime();

    private void OnRunStateChanged(object? sender, EventArgs e) => ShowState();

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        // The end is shown when its line is, so that nothing says "passed" over a trace that still grows. The run
        // itself is asked for nothing: it says that it is over before it has its result.
        if (e.Events[^1] is RunEnded end)
        {
            _result = end.Result;
            ShowState();
        }
    }

    private void OnGraphChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScenarioGraphViewModel.HasScenario))
        {
            StartCommand.NotifyCanExecuteChanged();
            StepCommand.NotifyCanExecuteChanged();
        }

        LookOutside();
    }

    private void OnDeskChanged(object? sender, EventArgs e)
    {
        var (isAnother, hadLine) = (_desk.Project?.Id != _project, HasLine);
        _project = _desk.Project?.Id;
        HasLine = _desk.Project?.Products.Count > 0;

        if (isAnother)
        {
            _feed.Forget();
        }

        if (isAnother && HasLine)
        {
            _speeds[1] = SpeedToWatch(_desk.Project!.Plan);
            Speed = _speeds[RunsLine ? 1 : 0];
        }

        // Whoever makes something wants to see it made. From then on they say themselves what runs.
        if (isAnother || HasLine != hadLine)
        {
            RunsLine = HasLine;
        }

        LookOutside();
    }

    /// <summary>Gives the speed at which a lot comes in every few seconds: as fast as that is, and no faster than somebody can follow.</summary>
    private SpeedChoice SpeedToWatch(ProductionPlan plan)
        => Speeds.Last(choice => choice.Speed <= 1 || choice.Speed * SecondsToSeeALotComeIn <= (double)plan.ReleaseSeconds);

    private void LookOutside() => IsInRealTime = (RunsLine || _graph.Scenario is not null) && _desk.Project?.LeadsOutside(RunsLine ? null : _graph.Scenario?.Id) == true;

    private void OnLanguageChanged(object? sender, EventArgs e) => ShowState();

    private void ShowState()
    {
        ShowTime();
        IsRunning = _run is not null && _result is null;
        IsPaused = IsRunning && _run is { State: RunState.Paused };
        HasPassed = _result?.Outcome switch
        {
            RunOutcome.Passed or RunOutcome.Completed => true,
            RunOutcome.Failed => false,
            _ => null,
        };

        Status = _run is null ? string.Empty
            : _result is not null ? _texts[$"run.{_result.Outcome}"]
            : IsPaused ? WhereItStands(_run)
            : _texts["run.running"];
    }

    private string WhereItStands(ISimulationRun run)
        => run.StandsAt is { Count: > 0 } stands && run.Request.Project.FindScenario(stands[0].Scenario)?.FindNode(stands[0].Node) is { } next
            ? _texts.Fill(stands.Count > 1 ? "run.paused-before-some" : "run.paused-before", ("step", _texts.TitleOf(next)), ("count", $"{stands.Count - 1}"))
            : _texts["run.paused"];

    private void ShowTime()
    {
        if (_run is null)
        {
            (Elapsed, IsClockItsOwn) = (NoTime, false);
        }
        else if (_run is { } run)
        {
            // A line runs for days, and says so in hours.
            var (time, hours) = (run.Elapsed, (int)run.Elapsed.TotalHours);
            Elapsed = (hours > 0 ? $"{hours}:" : string.Empty) + time.ToString(@"mm\:ss\.f", CultureInfo.InvariantCulture);

            // When it is over it stays as it was, for as long as its trace is there to be read.
            if (_result is null && run.State != RunState.Ended)
            {
                IsClockItsOwn = (run.StartedAt + run.Elapsed - _time.GetUtcNow()).Duration() > TimeSpan.FromSeconds(1);
            }
        }
    }
}
