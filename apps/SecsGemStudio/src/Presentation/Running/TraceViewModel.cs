// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Running;

/// <summary>What kind of line it is, for its colour and for what is left out.</summary>
public enum TraceKind
{
    /// <summary>A message.</summary>
    Message,

    /// <summary>What HSMS says to keep a link: Select, Linktest and so on.</summary>
    Control,

    /// <summary>A step that began, waits or is done.</summary>
    Step,

    /// <summary>A lot of the line is somewhere else.</summary>
    Lot,

    /// <summary>A link or a machine is in another state.</summary>
    State,

    /// <summary>An alarm.</summary>
    Alarm,

    /// <summary>What a step has written.</summary>
    Log,

    /// <summary>Something that is not as it should be.</summary>
    Issue,

    /// <summary>Something that the scenario made to go wrong.</summary>
    Fault,

    /// <summary>The end, and it is good.</summary>
    Passed,

    /// <summary>The end, and it is not.</summary>
    Failed,
}

/// <summary>How the trace says when something was.</summary>
public enum TraceTime
{
    /// <summary>As the clock on the wall has it, with thousandths of a second.</summary>
    Clock,

    /// <summary>As the clock on the wall has it, to the second.</summary>
    Short,

    /// <summary>How long after the run began.</summary>
    Elapsed,
}

/// <summary>A column of the trace, to put the lines in its order.</summary>
public enum TraceColumn
{
    /// <summary>When it was. What came first is first.</summary>
    Time,

    /// <summary>Who sent it, or whom it is about.</summary>
    From,

    /// <summary>The short name of a message.</summary>
    Name,

    /// <summary>What it says.</summary>
    Text,

    /// <summary>The step that it came from.</summary>
    Step,

    /// <summary>The lot that it has to do with.</summary>
    Lot,
}

/// <summary>A line of the trace.</summary>
public sealed class TraceRow : IDraggable
{
    private readonly TraceViewModel _trace;

    internal TraceRow(TraceViewModel trace, TraceEvent happened) => (_trace, Event) = (trace, happened);

    /// <summary>Gets what happened.</summary>
    public TraceEvent Event { get; }

    /// <inheritdoc/>
    public Dragged? Dragged => _trace.DraggedOf(Event);

    /// <summary>Gets what kind of line it is.</summary>
    public TraceKind Kind => TraceViewModel.KindOf(Event);

    /// <summary>Gets when it was, in the way that somebody chose.</summary>
    public string Time => _trace.TimeOf(Event.At);

    /// <summary>Gets when it was, with the day, and how long after the run began.</summary>
    public string TimeTip => _trace.TimeTipOf(Event.At);

    /// <summary>Gets who sent it, or whom it is about.</summary>
    public string From => _trace.Names(Event).From;

    /// <summary>Gets who got it, or nothing.</summary>
    public string To => _trace.Names(Event).To;

    /// <summary>Gets a value indicating whether it went from the host to the machine.</summary>
    public bool? IsFromHost => (Event is FaultHappened fault ? fault.From : (Event as FrameSent)?.From) switch
    {
        EndpointRole.Host => true,
        EndpointRole.Equipment => false,
        _ => null,
    };

    /// <summary>Gets the short name of a message, such as "S2F41".</summary>
    public string Name => (Event as FrameSent)?.Name ?? (Event as FaultHappened)?.Name ?? string.Empty;

    /// <summary>Gets what it says.</summary>
    public string Text => _trace.TextOf(Event);

    /// <summary>Gets the step that it came from, or nothing.</summary>
    public string Step => _trace.StepOf(Event);

    /// <summary>Gets the lot that it has to do with, or nothing.</summary>
    public string Lot => Event.Lot ?? string.Empty;

    /// <summary>Gets or sets what the order of the lines goes by. It is asked for often, and is not read again each time.</summary>
    internal string Key { get; set; } = string.Empty;
}

/// <summary>Where in the list a line is.</summary>
public enum TraceEnd
{
    /// <summary>It is the last one.</summary>
    Bottom,

    /// <summary>It is the first one.</summary>
    Top,

    /// <summary>Nobody can say.</summary>
    Anywhere,
}

/// <summary>What happened in the run, a line for each.</summary>
public sealed partial class TraceViewModel : ObservableObject, IDisposable
{
    /// <summary>The most lines that are shown. The run keeps more of them.</summary>
    internal const int MostRows = 20_000;

    private readonly bool[] _showsControl = [true, false];
    private readonly RunFeed _feed;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly IFrameReader _reader;
    private readonly IStudioSettings _settings;
    private readonly TimeProvider _time;
    private readonly List<TraceRow> _all = [];
    private readonly RowCollection<TraceRow> _rows = [];

    /// <summary>Makes it.</summary>
    public TraceViewModel(RunFeed feed, ISelection selection, IStudioTexts texts, IFrameReader reader, IStudioSettings settings, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(settings);
        (_feed, _selection, _texts, _reader, _settings, _time) = (feed, selection, texts, reader, settings, time);
        ShownTime = Enum.TryParse<TraceTime>(settings.TraceTime, out var kept) ? kept : TraceTime.Clock;
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
    }

    /// <summary>Gets the lines.</summary>
    public ObservableCollection<TraceRow> Rows => _rows;

    /// <summary>Gets a value indicating whether the lines have lots: it is the line that runs.</summary>
    [ObservableProperty]
    public partial bool HasLots { get; private set; }

    /// <summary>Gets or sets the only lot of which there are lines, or null for all of them.</summary>
    [ObservableProperty]
    public partial string? OnlyLot { get; set; }

    /// <summary>Gets a value indicating whether there is nothing to show.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets or sets a value indicating whether the steps have lines too.</summary>
    [ObservableProperty]
    public partial bool ShowsSteps { get; set; }

    /// <summary>Gets or sets a value indicating whether Select, Linktest and the like have lines too.</summary>
    /// <remarks>A line has a Linktest on one of its links all the time, so it begins without them. What somebody chooses stays, for each of the two.</remarks>
    [ObservableProperty]
    public partial bool ShowsControl { get; set; } = true;

    /// <summary>Gets or sets what somebody looks for.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets or sets how the lines say when they were.</summary>
    [ObservableProperty]
    public partial TraceTime ShownTime { get; set; }

    /// <summary>Gets the column that the lines are in the order of.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Newest))]
    public partial TraceColumn SortedBy { get; private set; }

    /// <summary>Gets a value indicating whether what would be last is first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Newest))]
    public partial bool IsDescending { get; private set; }

    /// <summary>Gets where the line of what happened last is: at the end, at the beginning, or anywhere.</summary>
    public TraceEnd Newest => SortedBy != TraceColumn.Time ? TraceEnd.Anywhere : IsDescending ? TraceEnd.Top : TraceEnd.Bottom;

    /// <summary>Gets or sets a value indicating whether the last line stays in sight.</summary>
    [ObservableProperty]
    public partial bool IsFollowing { get; set; } = true;

    /// <summary>Gets or sets the line that is selected.</summary>
    [ObservableProperty]
    public partial TraceRow? Selected { get; set; }

    /// <summary>Gets a value indicating whether anything has happened, whether it is shown or not.</summary>
    public bool HasLines => _all.Count > 0;

    /// <summary>Gets the message of the selected line in SML, or what it says.</summary>
    [ObservableProperty]
    public partial string Detail { get; private set; } = string.Empty;

    /// <summary>Gets what the selected line is.</summary>
    [ObservableProperty]
    public partial string DetailTitle { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public void Dispose()
    {
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _selection.Changed -= OnSelectionChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    /// <summary>Looks for something that has to be among the lines, such as a step.</summary>
    /// <remarks>A step that sends nothing has only the lines of its beginning and its end, and those are not always shown.</remarks>
    public void LookFor(string words)
    {
        Search = words;
        ShowsSteps |= Rows.Count == 0;
    }

    internal static TraceKind KindOf(TraceEvent happened) => happened switch
    {
        FrameSent { Kind: FrameKind.Data } => TraceKind.Message,
        FrameSent => TraceKind.Control,
        NodeStarted or NodeWaiting or NodeFinished => TraceKind.Step,
        LotChanged => TraceKind.Lot,
        LinkChanged or MachineChanged => TraceKind.State,
        AlarmChanged => TraceKind.Alarm,
        IssueNoted => TraceKind.Issue,
        FaultHappened => TraceKind.Fault,
        RunEnded { Result.Outcome: RunOutcome.Failed } => TraceKind.Failed,
        RunEnded => TraceKind.Passed,
        _ => TraceKind.Log,
    };

    /// <summary>Says when something was.</summary>
    internal string TimeOf(TimeSpan at) => ShownTime switch
    {
        TraceTime.Elapsed => at.ToString(@"mm\:ss\.fff", CultureInfo.InvariantCulture) is var rest && at.TotalHours >= 1 ? $"{(int)at.TotalHours}:{rest}" : rest,
        TraceTime.Short => OnTheWall(at).ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        _ => OnTheWall(at).ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
    };

    /// <summary>Says all that is known of when something was.</summary>
    internal string TimeTipOf(TimeSpan at)
        => $"{OnTheWall(at).ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)}\n+{at.TotalSeconds.ToString("0.000", CultureInfo.InvariantCulture)} s";

    /// <summary>Gives what somebody takes along from a line: the message with what was in it, or the alarm.</summary>
    internal Dragged? DraggedOf(TraceEvent happened) => happened switch
    {
        FrameSent { Kind: FrameKind.Data } frame => new DraggedMessage($"{frame.Name} {TextOf(frame)}", frame.Stream, frame.Function, frame.From == EndpointRole.Host ? MessageSender.Host : MessageSender.Equipment, _reader.ToSml(frame))
        {
            Machine = _feed.Run?.Request.Project.FindLink(frame.Link)?.Equipment.Endpoint,
            Subject = _reader.SubjectOf(frame),
        },
        AlarmChanged alarm => new DraggedPart($"ALID {AlarmOf(alarm)}", alarm.Machine, MachinePart.Alarm, (decimal)alarm.Alarm),
        _ => null,
    };

    /// <summary>Gives the names of who it is between, or whom it is about.</summary>
    internal (string From, string To) Names(TraceEvent happened)
    {
        var project = _feed.Run?.Request.Project;

        switch (happened)
        {
            case FrameSent frame when project?.FindLink(frame.Link) is { } link:
                return Between(link, frame.From);

            case FaultHappened fault when project?.FindLink(fault.Link) is { } link:
                return Between(link, fault.From ?? EndpointRole.Host);

            case LinkChanged change when project?.FindLink(change.Link) is { } link:
                return (NameOf(change.End == EndpointRole.Host ? link.Host.Endpoint : link.Equipment.Endpoint), string.Empty);

            case MachineChanged change:
                return (NameOf(change.Machine), string.Empty);

            case AlarmChanged change:
                return (NameOf(change.Machine), string.Empty);

            case LotChanged { Machine: { } machine }:
                return (NameOf(machine), string.Empty);

            case DoneByHand { Deed.Endpoint: { } machine }:
                return (NameOf(machine), string.Empty);

            default:
                return (string.Empty, string.Empty);
        }

        (string, string) Between(Link link, EndpointRole from)
        {
            var (host, machine) = (NameOf(link.Host.Endpoint), NameOf(link.Equipment.Endpoint));
            return from == EndpointRole.Host ? (host, machine) : (machine, host);
        }

        string NameOf(Id<Endpoint> id) => project?.FindEndpoint(id)?.Name ?? id.Value;
    }

    /// <summary>Says what happened.</summary>
    internal string TextOf(TraceEvent happened) => happened switch
    {
        FrameSent { Kind: FrameKind.Data } frame => _reader.NameOf(frame) ?? _texts["trace.unknown-message"],
        FrameSent frame => _texts[$"trace.frame.{frame.Kind}"],
        NodeStarted => _texts["trace.started"],
        NodeWaiting { Until: { } until } => _texts.Fill("trace.waiting-until", ("time", TimeOf(until))),
        NodeWaiting => _texts["trace.waiting"],
        NodeFinished { Port: { } port } => _texts.Fill("trace.finished-at", ("port", _texts.PortName(port))),
        NodeFinished => _texts["trace.finished"],
        LotChanged change => LotTextOf(change),
        LogWritten log => log.Text,
        DoneByHand done => _texts.Fill("trace.by-hand", ("what", _texts.Deed(done.Deed, _feed.Run?.Request.Project))),
        IssueNoted noted => $"{noted.Issue.Code}: {_texts.Of(noted.Issue)}",
        FaultHappened fault => _texts[$"trace.fault.{fault.Fault}"],
        LinkChanged change => _texts[$"trace.link.{change.State}"],
        MachineChanged change => _texts[$"trace.machine.{change.State}"],
        AlarmChanged change => _texts.Fill(change.IsSet ? "trace.alarm-set" : "trace.alarm-cleared", ("alarm", AlarmOf(change))),
        RunEnded { Result: { Reason: { } reason } result } => $"{_texts[$"run.{result.Outcome}"]} {_texts.Of(reason)}",
        RunEnded { Result: var result } => _texts[$"run.{result.Outcome}"],
        _ => happened.ToString(),
    };

    /// <summary>Gives the title of the step that it came from.</summary>
    internal string StepOf(TraceEvent happened)
        => happened.Node is { } place && _feed.Run?.Request.Project.FindScenario(place.Scenario)?.FindNode(place.Node) is { } node ? _texts.TitleOf(node) : string.Empty;

    /// <summary>Gives the time of the clock on the wall. The run has a clock of its own that began there.</summary>
    private DateTimeOffset OnTheWall(TimeSpan at) => TimeZoneInfo.ConvertTime((_feed.Run?.StartedAt ?? default) + at, _time.LocalTimeZone);

    /// <summary>Puts the lines in the order of a column, or the other way round if they are in it.</summary>
    [RelayCommand]
    private void Sort(TraceColumn column)
    {
        (SortedBy, IsDescending) = (column, column == SortedBy && !IsDescending);
        Fill();
    }

    /// <summary>Puts the lines in the order of a column.</summary>
    /// <param name="column">The column.</param>
    /// <param name="isDescending">Whether what would be last is first.</param>
    public void SortBy(TraceColumn column, bool isDescending)
    {
        if ((column, isDescending) != (SortedBy, IsDescending))
        {
            (SortedBy, IsDescending) = (column, isDescending);
            Fill();
        }
    }

    private string LotTextOf(LotChanged change)
    {
        var route = _feed.Run?.Line?.Find(change.Lot ?? string.Empty)?.Product.Route ?? [];
        var text = _texts.Fill($"trace.lot.{change.State}", ("step", change.Step < route.Count ? route[change.Step].Name : $"{change.Step + 1}"));
        return change.Reason is { } reason ? $"{text} {_texts.Of(reason)}" : text;
    }

    private string AlarmOf(AlarmChanged change)
        => _feed.Run?.Request.Project.FindEndpoint(change.Machine)?.Definition.Alarms.Find(alarm => alarm.Id == change.Alarm) is { } known ? $"{known.Id} {known.Text}" : $"{change.Alarm}";

    private void OnRunStarted(object? sender, EventArgs e)
    {
        _all.Clear();
        Rows.Clear();
        (Selected, IsEmpty, IsFollowing) = (null, true, true);
        (HasLots, OnlyLot) = (_feed.Run?.Line is not null, null);
        ShowsControl = _showsControl[HasLots ? 1 : 0];

        if (!HasLots && SortedBy == TraceColumn.Lot)
        {
            (SortedBy, IsDescending) = (TraceColumn.Time, false);
        }
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        List<TraceRow> more = [];

        foreach (var happened in e.Events)
        {
            var row = new TraceRow(this, happened);
            _all.Add(row);

            if (Fits(row))
            {
                row.Key = KeyOf(row);
                more.Add(row);
            }
        }

        // What the run has forgotten is forgotten here as well, and not one line at a time.
        if (_all.Count > ITraceLog.MostKept + (ITraceLog.MostKept / 8))
        {
            _all.RemoveRange(0, _all.Count - ITraceLog.MostKept);
        }

        if (more.Count < RowCollection<TraceRow>.Few)
        {
            more.ForEach(row => Rows.Insert(PlaceOf(row), row));

            if (Rows.Count > MostRows)
            {
                LeaveOut(Rows, Rows.Count - MostRows);
            }
        }
        else
        {
            _rows.Change(rows =>
            {
                more.ForEach(row => rows.Insert(PlaceOf(row), row));

                if (rows.Count > MostRows)
                {
                    LeaveOut(rows, rows.Count - MostRows);
                }
            });
        }

        IsEmpty = Rows.Count == 0;
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (_selection.Current is not SelectedEvent happened)
        {
            Selected = null;
        }
        else if (Selected?.Event.Sequence != happened.Sequence)
        {
            // Somebody has clicked on the message on the floor.
            Selected = Rows.FirstOrDefault(row => row.Event.Sequence == happened.Sequence);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Fill();
        Tell(Selected);
    }

    partial void OnShownTimeChanged(TraceTime value)
    {
        _settings.TraceTime = value.ToString();
        Fill();
        Tell(Selected);
    }

    partial void OnShowsStepsChanged(bool value) => Fill();

    partial void OnShowsControlChanged(bool value)
    {
        _showsControl[HasLots ? 1 : 0] = value;
        Fill();
    }

    partial void OnOnlyLotChanged(string? value) => Fill();

    /// <summary>Shows the lines of all lots again.</summary>
    [RelayCommand]
    private void ShowAllLots() => OnlyLot = null;

    partial void OnSearchChanged(string value) => Fill();

    partial void OnSelectedChanged(TraceRow? value)
    {
        Tell(value);

        if (value is not null)
        {
            IsFollowing = false;
            var link = value.Event switch
            {
                FrameSent frame => frame.Link,
                LinkChanged change => change.Link,
                FaultHappened fault => fault.Link,
                _ => (Id<Link>?)null,
            };

            _selection.Select(new SelectedEvent(value.Event.Sequence, value.Event.Node?.Scenario, value.Event.Node?.Node, link));
        }
    }

    private void Tell(TraceRow? row)
    {
        DetailTitle = row is null ? string.Empty : $"{row.Name} {row.Text}".Trim();
        Detail = row?.Event switch
        {
            null => string.Empty,
            FrameSent { Kind: FrameKind.Data } frame => _reader.ToSml(frame),
            _ => row.Text,
        };
    }

    /// <summary>Shows the lines again: others are left out now, or they say the same in another language.</summary>
    private void Fill()
    {
        var selected = Selected;

        // A row that is the same object is not read again by whoever shows it.
        var rows = _all.Where(Fits).TakeLast(MostRows).Select(row => new TraceRow(this, row.Event)).ToList();
        rows.ForEach(row => row.Key = KeyOf(row));
        rows.Sort(Compare);
        _rows.Change(shown =>
        {
            shown.Clear();
            shown.AddRange(rows);
        });

        Selected = selected is null ? null : Rows.FirstOrDefault(row => row.Event == selected.Event);
        IsEmpty = Rows.Count == 0;
    }

    private string KeyOf(TraceRow row) => SortedBy switch
    {
        TraceColumn.From => $"{row.From} {row.To}".Trim(),
        TraceColumn.Name => OrderOf(row.Name),
        TraceColumn.Text => row.Text,
        TraceColumn.Step => row.Step,
        TraceColumn.Lot => row.Lot,
        _ => string.Empty,
    };

    /// <summary>S2F41 comes before S10F3, which it does not as a text.</summary>
    private static string OrderOf(string name)
        => name.Split('S', 'F') is [_, var stream, var function] && int.TryParse(stream, CultureInfo.InvariantCulture, out var one) && int.TryParse(function, CultureInfo.InvariantCulture, out var other)
            ? $"{one:000}{other:000}"
            : name;

    /// <summary>Of two that are the same in a column the older one comes first, whichever way the column goes.</summary>
    private int Compare(TraceRow one, TraceRow other)
    {
        // What has nothing there is no answer to what somebody looks for, so it is always below.
        if (SortedBy != TraceColumn.Time && one.Key.Length == 0 != (other.Key.Length == 0))
        {
            return one.Key.Length == 0 ? 1 : -1;
        }

        var order = SortedBy == TraceColumn.Time ? one.Event.Sequence.CompareTo(other.Event.Sequence) : string.Compare(one.Key, other.Key, _texts.Culture, CompareOptions.IgnoreCase);
        return order != 0 ? (IsDescending ? -order : order) : one.Event.Sequence.CompareTo(other.Event.Sequence);
    }

    /// <summary>Finds where a line belongs that is newer than all there are.</summary>
    private int PlaceOf(TraceRow row)
    {
        if (Newest == TraceEnd.Bottom)
        {
            return Rows.Count;
        }

        var (from, to) = (0, Rows.Count);

        while (from < to)
        {
            var middle = (from + to) / 2;
            (from, to) = Compare(Rows[middle], row) <= 0 ? (middle + 1, to) : (from, middle);
        }

        return from;
    }

    /// <summary>Leaves out the oldest lines, wherever they are.</summary>
    private void LeaveOut(IList<TraceRow> rows, int count)
    {
        if (Newest == TraceEnd.Bottom)
        {
            if (rows is List<TraceRow> all)
            {
                all.RemoveRange(0, count);
                return;
            }

            for (; count > 0; count--)
            {
                rows.RemoveAt(0);
            }

            return;
        }

        var last = rows.Select(row => row.Event.Sequence).Order().ElementAt(count - 1);

        for (var index = rows.Count - 1; index >= 0; index--)
        {
            if (rows[index].Event.Sequence <= last)
            {
                rows.RemoveAt(index);
            }
        }
    }

    private bool Fits(TraceRow row) => (OnlyLot is null || row.Event.Lot == OnlyLot) && row.Kind switch
    {
        TraceKind.Step => ShowsSteps,
        TraceKind.Control => ShowsControl,
        _ => true,
    } && (Search.Length == 0 || Folding.Matches(Search, row.Name, row.Text, row.From, row.To, row.Step, row.Lot));
}
