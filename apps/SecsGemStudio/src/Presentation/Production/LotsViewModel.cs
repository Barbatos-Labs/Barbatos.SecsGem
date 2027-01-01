// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Production;

/// <summary>Which lots are in the list.</summary>
public enum LotFilter
{
    /// <summary>All of them.</summary>
    All,

    /// <summary>Those that have not left the line.</summary>
    InLine,

    /// <summary>Those that are on hold.</summary>
    Held,

    /// <summary>Those that have left it.</summary>
    Done,
}

/// <summary>A filter that somebody can choose.</summary>
public sealed record LotFilterChoice(LotFilter Filter, string Text)
{
    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>The lots of the line: where each of them is, where it has been, and what became of its units.</summary>
public sealed partial class LotsViewModel : ObservableObject, IDisposable
{
    // The feed says ten times a second that time has passed. Nobody reads a table that fast.
    private const int TicksBetween = 3;

    private readonly RunFeed _feed;
    private readonly FollowedLot _followed;
    private readonly ProjectDesk _desk;
    private readonly ICodePrinter _printer;
    private readonly StudioPages _pages;
    private readonly TraceViewModel _trace;
    private readonly TimeProvider _time;
    private readonly Dictionary<string, LotRow> _all = [];
    private readonly RowCollection<LotRow> _rows = [];
    private LotInfo? _told;
    private int _ticks;
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public LotsViewModel(RunFeed feed, FollowedLot followed, ProjectDesk desk, ICodePrinter printer, StudioPages pages, TraceViewModel trace, IStudioTexts texts, TimeProvider time)
    {
        (_feed, _followed, _desk, _printer, _pages, _trace, Texts, _time) = (feed, followed, desk, printer, pages, trace, texts, time);
        Filters = ChoicesOf();
        Filter = Filters[0];
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _feed.Ticked += OnTicked;
        _desk.Changed += OnDeskChanged;
        _followed.Changed += OnFollowedChanged;
        Texts.Changed += OnLanguageChanged;
        CanMake = _desk.Project?.Products.Count > 0;
    }

    /// <summary>Gets the lots, the one that came last first.</summary>
    public ObservableCollection<LotRow> Rows => _rows;

    /// <summary>Gets or sets the one that is selected. The drawing and the floor follow it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    [NotifyCanExecuteChangedFor(nameof(ReleaseCommand), nameof(ShowTraceCommand))]
    public partial LotRow? Selected { get; set; }

    /// <summary>Gets a value indicating whether one is.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets a value indicating whether there is no line that has run.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets a value indicating whether the project makes something, so that somebody could run it.</summary>
    [ObservableProperty]
    public partial bool CanMake { get; private set; }

    /// <summary>Gets how many lots there are, and how they are.</summary>
    [ObservableProperty]
    public partial string Count { get; private set; } = string.Empty;

    /// <summary>Gets how much has come out of the line.</summary>
    [ObservableProperty]
    public partial string Output { get; private set; } = string.Empty;

    /// <summary>Gets how many lots are on hold.</summary>
    [ObservableProperty]
    public partial int Held { get; private set; }

    /// <summary>Gets the filters to choose from.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LotFilterChoice> Filters { get; private set; }

    /// <summary>Gets or sets which lots are in the list.</summary>
    [ObservableProperty]
    public partial LotFilterChoice? Filter { get; set; }

    /// <summary>Gets or sets what somebody looks for.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets where the selected lot has been, in order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<VisitRow> Visits { get; private set; } = [];

    /// <summary>Gets its units.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<UnitRow> Units { get; private set; } = [];

    /// <summary>Gets or sets the unit whose code is shown.</summary>
    [ObservableProperty]
    public partial UnitRow? Unit { get; set; }

    /// <summary>Gets that code as it is printed, or null if it does not go into one.</summary>
    [ObservableProperty]
    public partial PrintedCode? Printed { get; private set; }

    /// <summary>Gets or sets a value indicating whether codes are QR, and not Data Matrix.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMatrix))]
    public partial bool IsQr { get; set; }

    /// <summary>Gets or sets a value indicating whether it is a Data Matrix.</summary>
    public bool IsMatrix
    {
        get => !IsQr;
        set => IsQr = !value;
    }

    /// <summary>Gets why the selected lot is on hold, or nothing.</summary>
    [ObservableProperty]
    public partial string Trouble { get; private set; } = string.Empty;

    internal IStudioTexts Texts { get; }

    private ILine? Line => _feed.Run?.Line;

    private bool CanRelease => Selected is { State: LotState.Held };

    /// <inheritdoc/>
    public void Dispose()
    {
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _feed.Ticked -= OnTicked;
        _desk.Changed -= OnDeskChanged;
        _followed.Changed -= OnFollowedChanged;
        Texts.Changed -= OnLanguageChanged;
    }

    /// <summary>Lets a lot go on that is on hold: the one that is selected, or another.</summary>
    [RelayCommand(CanExecute = nameof(CanRelease))]
    private void Release(LotRow? row)
    {
        if ((row ?? Selected) is { } lot && Line?.Release(lot.Id) == true)
        {
            Look();
        }
    }

    /// <summary>Lets all go on that are on hold.</summary>
    [RelayCommand]
    private void ReleaseAll()
    {
        foreach (var row in _all.Values.Where(row => row.State == LotState.Held).ToList())
        {
            Line?.Release(row.Id);
        }

        Look();
    }

    /// <summary>Shows what the trace has of a lot, and of no other.</summary>
    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void ShowTrace(LotRow? row)
    {
        if ((row ?? Selected) is { } lot)
        {
            _trace.OnlyLot = lot.Id;
            _pages.Show(StudioPage.Trace);
        }
    }

    /// <summary>Goes to where somebody says what the project makes.</summary>
    [RelayCommand]
    private void ShowProduction() => _pages.Show(StudioPage.Production);

    /// <summary>Finds a lot in the list by what is written on its papers.</summary>
    public LotRow? RowOf(string lot) => _all.GetValueOrDefault(lot);

    internal string NameOf(Id<Endpoint> machine) => _feed.Run?.Request.Project.FindEndpoint(machine)?.Name ?? machine.Value;

    internal string ClockOf(TimeSpan at)
        => TimeZoneInfo.ConvertTime((_feed.Run?.StartedAt ?? default) + at, _time.LocalTimeZone).ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private void OnRunStarted(object? sender, EventArgs e)
    {
        _all.Clear();
        _rows.Clear();
        (Selected, _told) = (null, null);
        Look();
    }

    private void OnTicked(object? sender, EventArgs e)
    {
        if (++_ticks % TicksBetween == 0)
        {
            Look();
        }
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        // No tick comes after the end.
        if (e.Events[^1] is RunEnded)
        {
            Look();
        }
    }

    private void OnDeskChanged(object? sender, EventArgs e) => CanMake = _desk.Project?.Products.Count > 0;

    private void OnFollowedChanged(object? sender, EventArgs e) => Selected = _followed.Lot is { } lot ? RowOf(lot) : null;

    partial void OnSelectedChanged(LotRow? value)
    {
        // A list that is filled again lets go of what was selected, and that says nothing.
        if (!_isShowing)
        {
            _followed.Lot = value?.Id;
            Tell();
        }
    }

    partial void OnFilterChanged(LotFilterChoice? value)
    {
        if (value is not null)
        {
            Fill();
        }
    }

    partial void OnSearchChanged(string value) => Fill();

    partial void OnUnitChanged(UnitRow? value) => Print();

    partial void OnIsQrChanged(bool value) => Print();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        var chosen = Filter?.Filter;
        Filters = ChoicesOf();
        Filter = Filters.First(choice => choice.Filter == (chosen ?? LotFilter.All));

        foreach (var row in _all.Values)
        {
            row.Retell();
        }

        _told = null;
        Look();
    }

    private IReadOnlyList<LotFilterChoice> ChoicesOf() => [.. Enum.GetValues<LotFilter>().Select(filter => new LotFilterChoice(filter, Texts[$"lots.filter.{filter}"]))];

    /// <summary>Takes over what the line has now.</summary>
    private void Look()
    {
        IsEmpty = Line is null;

        if (Line is not { } line || _feed.Run is not { } run)
        {
            (Count, Output, Held) = (string.Empty, string.Empty, 0);
            Tell();
            return;
        }

        var (now, count, lots) = (run.Elapsed, line.Count, line.Lots);
        var isOther = false;

        foreach (var lot in lots)
        {
            if (!_all.TryGetValue(lot.Id, out var row))
            {
                _all.Add(lot.Id, row = new LotRow(this, lot));
                isOther = true;
            }

            isOther |= row.State != lot.State;

            // One that has left the line stays as it was.
            if (row.Info != lot || lot.State != LotState.Done || row.Time.Length == 0)
            {
                row.Show(lot, now);
            }
        }

        if (_all.Count > lots.Count)
        {
            var known = lots.Select(lot => lot.Id).ToHashSet();

            foreach (var gone in _all.Keys.Where(lot => !known.Contains(lot)).ToList())
            {
                _all.Remove(gone);
            }

            isOther = true;
        }

        if (isOther)
        {
            Fill();
        }

        Held = count.Held;
        Count = Texts.Fill("lots.count", ("released", $"{count.Released}"), ("waiting", $"{count.Waiting}"), ("running", $"{count.Running}"), ("held", $"{count.Held}"), ("done", $"{count.Done}"));
        Output = count.Done == 0 ? string.Empty : Texts.Fill(
            "lots.output",
            ("good", $"{count.Good}"),
            ("all", $"{count.Good + count.Bad}"),
            ("yield", (100.0 * count.Good / Math.Max(1, count.Good + count.Bad)).ToString("0.0", Texts.Culture)),
            ("time", Texts.Length(count.Through)));
        Tell();
    }

    /// <summary>Shows those that somebody wants to see, the one that came last first.</summary>
    private void Fill()
    {
        // The one that somebody reads does not go away while they do, because it has just left the line.
        var wanted = _all.Values.Where(row => Fits(row) || row == Selected).OrderByDescending(row => row.Info.Number).ToList();

        if (wanted.SequenceEqual(_rows))
        {
            return;
        }

        var selected = Selected;
        _isShowing = true;

        // Most often there is a new one on top, and the others stay where they are.
        if (wanted.Count - _rows.Count is > 0 and < 4 and var more && wanted.Skip(more).SequenceEqual(_rows))
        {
            for (var index = more - 1; index >= 0; index--)
            {
                _rows.Insert(0, wanted[index]);
            }
        }
        else
        {
            _rows.Change(rows =>
            {
                rows.Clear();
                rows.AddRange(wanted);
            });
        }

        Selected = selected is not null && _all.ContainsKey(selected.Id) ? selected : null;
        _isShowing = false;

        if (selected is not null && Selected is null)
        {
            _followed.Lot = null;
        }
    }

    private bool Fits(LotRow row) => Filter?.Filter switch
    {
        LotFilter.InLine => row.State != LotState.Done,
        LotFilter.Held => row.State == LotState.Held,
        LotFilter.Done => row.State == LotState.Done,
        _ => true,
    } && (Search.Length == 0 || Folding.Matches(Search, row.Id, row.Product, row.Step, row.Machine, row.StateText) || HasWorkedOn(row, Search));

    /// <summary>Asks whether a lot had a material, or has a unit, whose number somebody has before them.</summary>
    private bool HasWorkedOn(LotRow row, string number)
        => row.Info.Visits.Any(visit => visit.Materials.Any(material => material.Contains(number, StringComparison.OrdinalIgnoreCase)))
            || (number.Length > row.Id.Length && number.Contains(row.Id, StringComparison.OrdinalIgnoreCase)
                && _feed.Run?.Line?.UnitsOf(row.Id).Any(unit => unit.Code.Equals(number, StringComparison.OrdinalIgnoreCase)) == true);

    /// <summary>Says all that is known of the lot that is selected, if it is not what was said before.</summary>
    private void Tell()
    {
        var info = Selected?.Info;

        if (info == _told && (info is null) == (Visits.Count == 0 && Units.Count == 0))
        {
            return;
        }

        var (isSame, unit) = (info?.Id == _told?.Id, Unit?.Number);
        _told = info;
        Trouble = info?.Trouble is { } trouble ? Texts.Of(trouble) : string.Empty;
        Visits = info is null ? [] : [.. info.Visits.Select(visit => RowOf(visit, info))];
        Units = info is null || Line is not { } line ? [] : [.. line.UnitsOf(info.Id).Select(unit => RowOf(unit, info))];
        Unit = Units.FirstOrDefault(row => isSame && row.Number == unit) ?? Units.FirstOrDefault(row => row.IsBad) ?? Units.FirstOrDefault();
        ReleaseCommand.NotifyCanExecuteChanged();
    }

    private VisitRow RowOf(LotVisit visit, LotInfo lot) => new(
        visit,
        StepOf(lot, visit.Step),
        NameOf(visit.Machine),
        ClockOf(visit.From),
        visit.To is { } to ? Texts.Length(to - visit.From) : string.Empty,
        visit.Bad.Count == 0 ? string.Empty : $"{visit.Bad.Count}",
        string.Join(", ", visit.Materials),
        visit.Trouble is { } trouble ? Texts.Of(trouble) : string.Empty);

    private UnitRow RowOf(UnitInfo unit, LotInfo lot) => new(
        unit,
        unit.BadAt is not { } step ? Texts["lots.unit-good"]
            : unit.Reason.Length == 0 ? Texts.Fill("lots.unit-bad", ("step", StepOf(lot, step)))
            : Texts.Fill("lots.unit-bad-reason", ("step", StepOf(lot, step)), ("reason", unit.Reason)));

    private static string StepOf(LotInfo lot, int step) => step < lot.Product.Route.Count ? lot.Product.Route[step].Name : $"{step + 1}";

    private void Print() => Printed = Unit is { } unit ? _printer.Print(unit.Code, IsQr ? CodeSymbol.Qr : CodeSymbol.DataMatrix) : null;
}
