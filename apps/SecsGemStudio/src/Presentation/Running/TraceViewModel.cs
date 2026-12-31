// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;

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

/// <summary>A line of the trace.</summary>
public sealed class TraceRow
{
    private readonly TraceViewModel _trace;

    internal TraceRow(TraceViewModel trace, TraceEvent happened) => (_trace, Event) = (trace, happened);

    /// <summary>Gets what happened.</summary>
    public TraceEvent Event { get; }

    /// <summary>Gets what kind of line it is.</summary>
    public TraceKind Kind => TraceViewModel.KindOf(Event);

    /// <summary>Gets when, on the clock of the run.</summary>
    public string Time => Event.At.ToString(Event.At.TotalHours >= 1 ? @"h\:mm\:ss\.fff" : @"mm\:ss\.fff", CultureInfo.InvariantCulture);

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
}

/// <summary>What happened in the run, a line for each.</summary>
public sealed partial class TraceViewModel : ObservableObject, IDisposable
{
    /// <summary>The most lines that are shown. The run keeps all of them.</summary>
    internal const int MostRows = 20_000;

    private readonly RunFeed _feed;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly IFrameReader _reader;
    private readonly List<TraceRow> _all = [];

    /// <summary>Makes it.</summary>
    public TraceViewModel(RunFeed feed, ISelection selection, IStudioTexts texts, IFrameReader reader)
    {
        (_feed, _selection, _texts, _reader) = (feed, selection, texts, reader);
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
    }

    /// <summary>Gets the lines.</summary>
    public ObservableCollection<TraceRow> Rows { get; } = [];

    /// <summary>Gets a value indicating whether there is nothing to show.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets or sets a value indicating whether the steps have lines too.</summary>
    [ObservableProperty]
    public partial bool ShowsSteps { get; set; }

    /// <summary>Gets or sets a value indicating whether Select, Linktest and the like have lines too.</summary>
    [ObservableProperty]
    public partial bool ShowsControl { get; set; } = true;

    /// <summary>Gets or sets what somebody looks for.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the last line stays in sight.</summary>
    [ObservableProperty]
    public partial bool IsFollowing { get; set; } = true;

    /// <summary>Gets or sets the line that is selected.</summary>
    [ObservableProperty]
    public partial TraceRow? Selected { get; set; }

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

    internal static TraceKind KindOf(TraceEvent happened) => happened switch
    {
        FrameSent { Kind: FrameKind.Data } => TraceKind.Message,
        FrameSent => TraceKind.Control,
        NodeStarted or NodeWaiting or NodeFinished => TraceKind.Step,
        LinkChanged or MachineChanged => TraceKind.State,
        AlarmChanged => TraceKind.Alarm,
        IssueNoted => TraceKind.Issue,
        FaultHappened => TraceKind.Fault,
        RunEnded { Result.Outcome: RunOutcome.Failed } => TraceKind.Failed,
        RunEnded => TraceKind.Passed,
        _ => TraceKind.Log,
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
        NodeWaiting { Until: { } until } => _texts.Fill("trace.waiting-until", ("time", Seconds(until))),
        NodeWaiting => _texts["trace.waiting"],
        NodeFinished { Port: { } port } => _texts.Fill("trace.finished-at", ("port", _texts.PortName(port))),
        NodeFinished => _texts["trace.finished"],
        LogWritten log => log.Text,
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

    private static string Seconds(TimeSpan time) => time.ToString(@"mm\:ss\.fff", CultureInfo.InvariantCulture);

    private string AlarmOf(AlarmChanged change)
        => _feed.Run?.Request.Project.FindEndpoint(change.Machine)?.Definition.Alarms.Find(alarm => alarm.Id == change.Alarm) is { } known ? $"{known.Id} {known.Text}" : $"{change.Alarm}";

    private void OnRunStarted(object? sender, EventArgs e)
    {
        _all.Clear();
        Rows.Clear();
        (Selected, IsEmpty, IsFollowing) = (null, true, true);
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        foreach (var happened in e.Events)
        {
            var row = new TraceRow(this, happened);
            _all.Add(row);

            if (Fits(row))
            {
                Rows.Add(row);
            }
        }

        while (Rows.Count > MostRows)
        {
            Rows.RemoveAt(0);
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

    partial void OnShowsStepsChanged(bool value) => Fill();

    partial void OnShowsControlChanged(bool value) => Fill();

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
        Rows.Clear();

        foreach (var row in _all.Where(Fits).TakeLast(MostRows))
        {
            // A row that is the same object is not read again by whoever shows it.
            Rows.Add(new TraceRow(this, row.Event));
        }

        Selected = selected is null ? null : Rows.FirstOrDefault(row => row.Event == selected.Event);
        IsEmpty = Rows.Count == 0;
    }

    private bool Fits(TraceRow row) => row.Kind switch
    {
        TraceKind.Step => ShowsSteps,
        TraceKind.Control => ShowsControl,
        _ => true,
    } && (Search.Length == 0 || Folding.Matches(Search, row.Name, row.Text, row.From, row.To, row.Step));
}
